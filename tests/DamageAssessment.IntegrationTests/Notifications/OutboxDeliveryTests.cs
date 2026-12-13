namespace DamageAssessment.IntegrationTests;

/// <summary>What is sent, when it is retried, and when an event is finished (BL-92..BL-94, BL-99).</summary>
[TestFixture]
public sealed class OutboxDeliveryTests : OutboxTestBase
{
    [Test, Property("Rule", "BL-92"), Property("Rule", "BL-98"), Property("Rule", "BL-99")]
    public async Task Cycle_DeliversTheStoredEvent_WithIdsTypeAndSequence()
    {
        var requestId = await CreateRequestAsync(SeededCorporations.ApiKeyA, "ORD-1");
        var stored = await SingleEventAsync(requestId);

        await Dispatcher.RunCycleAsync(CancellationToken.None);

        var hit = Receiver.Hits.Single();
        Assert.That(hit.Path, Is.EqualTo("a"));
        Assert.That(hit.EventId, Is.EqualTo(stored.Id));
        Assert.That(hit.RequestId, Is.EqualTo(requestId));
        Assert.That(hit.Type, Is.EqualTo("AssessmentRequestCreated"));
        Assert.That(hit.Sequence, Is.EqualTo(1));
        var after = await SingleEventAsync(requestId);
        Assert.That(after.Status, Is.EqualTo("Delivered"));
        Assert.That(after.FailedAttempts, Is.EqualTo(0));
        Assert.That(after.LeaseToken, Is.Null);
    }

    [Test, Property("Rule", "BL-92")]
    public async Task Cycle_DoesNotSendADeliveredEventAgain()
    {
        await CreateRequestAsync(SeededCorporations.ApiKeyA, "ORD-1");
        await Dispatcher.RunCycleAsync(CancellationToken.None);
        Advance(TimeSpan.FromMinutes(20));

        await Dispatcher.RunCycleAsync(CancellationToken.None);

        Assert.That(Receiver.Hits, Has.Count.EqualTo(1));
    }

    [Test, Property("Rule", "BL-93"), Property("Rule", "BL-98")]
    public async Task Cycle_AfterANon2xxAnswer_CountsOneFailureAndRetriesAfterTheBackoff()
    {
        var requestId = await CreateRequestAsync(SeededCorporations.ApiKeyA, "ORD-1");
        Receiver.For("a").StatusCode = 500;
        var failedAt = Factory.Clock.GetUtcNow();

        await Dispatcher.RunCycleAsync(CancellationToken.None);

        var failed = await SingleEventAsync(requestId);
        Assert.That(failed.Status, Is.EqualTo("Pending"));
        Assert.That(failed.FailedAttempts, Is.EqualTo(1));
        Assert.That(failed.NextAttemptAtUtc, Is.EqualTo(failedAt + TimeSpan.FromSeconds(5)));
        Assert.That(failed.LastError, Is.EqualTo("HTTP 500"));
        Assert.That(failed.LeaseToken, Is.Null);

        // Not due yet: nothing is sent before the backoff has passed.
        await Dispatcher.RunCycleAsync(CancellationToken.None);
        Assert.That(Receiver.Hits, Has.Count.EqualTo(1));

        Receiver.For("a").StatusCode = 200;
        Advance(TimeSpan.FromSeconds(5));
        await Dispatcher.RunCycleAsync(CancellationToken.None);

        var delivered = await SingleEventAsync(requestId);
        Assert.That(Receiver.Hits, Has.Count.EqualTo(2));
        Assert.That(delivered.Status, Is.EqualTo("Delivered"));
        Assert.That(delivered.FailedAttempts, Is.EqualTo(1));
    }

    [Test, Property("Rule", "BL-93"), Property("Rule", "BL-98")]
    public async Task Cycle_BacksOffAlongTheScheduleAndMarksTheEventFailedAfterFiveFailures()
    {
        var requestId = await CreateRequestAsync(SeededCorporations.ApiKeyA, "ORD-1");
        Receiver.For("a").StatusCode = 503;
        var expectedDelays = new[] { 5, 30, 120, 600 };

        for (var failures = 1; failures <= 4; failures++)
        {
            var at = Factory.Clock.GetUtcNow();
            await Dispatcher.RunCycleAsync(CancellationToken.None);
            var row = await SingleEventAsync(requestId);
            Assert.That(row.FailedAttempts, Is.EqualTo(failures));
            Assert.That(row.NextAttemptAtUtc, Is.EqualTo(at + TimeSpan.FromSeconds(expectedDelays[failures - 1])));
            Advance(TimeSpan.FromSeconds(expectedDelays[failures - 1]));
        }

        await Dispatcher.RunCycleAsync(CancellationToken.None);

        var last = await SingleEventAsync(requestId);
        Assert.That(last.Status, Is.EqualTo("Failed"));
        Assert.That(last.FailedAttempts, Is.EqualTo(5));
        Assert.That(Receiver.Hits, Has.Count.EqualTo(5));

        // Kept, never retried again.
        Advance(TimeSpan.FromHours(1));
        await Dispatcher.RunCycleAsync(CancellationToken.None);
        Assert.That(Receiver.Hits, Has.Count.EqualTo(5));
        Assert.That((await SingleEventAsync(requestId)).Status, Is.EqualTo("Failed"));
    }

    [Test, Property("Rule", "BL-93")]
    public async Task Cycle_WhenTheReceiverIsTooSlow_CountsATimeoutAsAFailedAttempt()
    {
        var requestId = await CreateRequestAsync(SeededCorporations.ApiKeyA, "ORD-1");
        Receiver.For("a").Delay = Policy.AttemptTimeout + TimeSpan.FromSeconds(2);

        await Dispatcher.RunCycleAsync(CancellationToken.None);

        var row = await SingleEventAsync(requestId);
        Assert.That(row.Status, Is.EqualTo("Pending"));
        Assert.That(row.FailedAttempts, Is.EqualTo(1));
        Assert.That(row.LastError, Is.EqualTo("timeout"));
    }

    [Test, Property("Rule", "BL-93")]
    public async Task Cycle_WhenNothingListens_CountsAConnectionErrorAsAFailedAttempt()
    {
        var requestId = await CreateRequestAsync(SeededCorporations.ApiKeyA, "ORD-1");
        await WebhookTargets.SetAsync(SeededCorporations.A, "http://127.0.0.1:1/hooks/a"); // nothing listens on port 1

        await Dispatcher.RunCycleAsync(CancellationToken.None);

        var row = await SingleEventAsync(requestId);
        Assert.That(row.Status, Is.EqualTo("Pending"));
        Assert.That(row.FailedAttempts, Is.EqualTo(1));
        Assert.That(row.LastError, Does.StartWith("connection error"));
    }

    [Test, Property("Rule", "BL-94")]
    public async Task Cycle_ForACorporationWithoutWebhookUrl_MarksTheEventNotApplicableAndSendsNothing()
    {
        var requestId = await CreateRequestAsync(SeededCorporations.ApiKeyA, "ORD-1");
        await WebhookTargets.SetAsync(SeededCorporations.A, null);

        await Dispatcher.RunCycleAsync(CancellationToken.None);
        Advance(TimeSpan.FromHours(1));
        await Dispatcher.RunCycleAsync(CancellationToken.None);

        var row = await SingleEventAsync(requestId);
        Assert.That(row.Status, Is.EqualTo("NotApplicable"));
        Assert.That(row.FailedAttempts, Is.EqualTo(0));
        Assert.That(Receiver.Hits, Is.Empty);
    }

    [Test, Property("Rule", "BL-101")]
    public async Task Cycle_UsesTheWebhookUrlOfTheMomentOfDelivery_NotOfCreation()
    {
        await CreateRequestAsync(SeededCorporations.ApiKeyA, "ORD-1");
        await WebhookTargets.SetAsync(SeededCorporations.A, Receiver.UrlFor("moved"));

        await Dispatcher.RunCycleAsync(CancellationToken.None);

        Assert.That(Receiver.Hits.Single().Path, Is.EqualTo("moved"));
    }

    [Test, Property("Rule", "BL-90"), Property("Rule", "BL-92")]
    public async Task Cycle_DeliversStatusChangeEvents_WithTheRequestVersionAsSequence()
    {
        var requestId = await CreateRequestAsync(SeededCorporations.ApiKeyA, "ORD-1");
        var transition = new HttpRequestMessage(HttpMethod.Post, $"/api/assessment-requests/{requestId}/transitions")
        {
            Content = new StringContent("""{"action":"Start"}""", System.Text.Encoding.UTF8, "application/json"),
        };
        transition.Headers.Add("X-Api-Key", SeededCorporations.ApiKeyA);
        transition.Headers.Add("If-Match", "\"1\"");
        Assert.That((await Client.SendAsync(transition)).StatusCode, Is.EqualTo(System.Net.HttpStatusCode.OK));

        await Dispatcher.RunCycleAsync(CancellationToken.None);

        Assert.That(Receiver.Hits.Select(h => (h.Type, h.Sequence)),
            Is.EquivalentTo(new[] { ("AssessmentRequestCreated", 1), ("AssessmentRequestStatusChanged", 2) }));
    }

    [Test, Property("Rule", "BL-93")]
    public async Task Cycle_WithAnUnusableWebhookUrl_CountsAFailedAttempt_AndDoesNotDisturbOtherEvents()
    {
        var bad = await CreateRequestAsync(SeededCorporations.ApiKeyA, "ORD-BAD");
        var good = await CreateRequestAsync(SeededCorporations.ApiKeyB, "ORD-GOOD");
        await WebhookTargets.SetAsync(SeededCorporations.A, "ftp://example.invalid/hook");

        await Dispatcher.RunCycleAsync(CancellationToken.None);

        var badRow = await SingleEventAsync(bad);
        Assert.That(badRow.FailedAttempts, Is.EqualTo(1));
        Assert.That(badRow.LastError, Is.EqualTo("invalid webhook URL"));
        Assert.That((await SingleEventAsync(good)).Status, Is.EqualTo("Delivered"));
    }
}
