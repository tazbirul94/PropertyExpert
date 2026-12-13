using DamageAssessment.Application.Notifications;
using Microsoft.Extensions.Logging;

namespace DamageAssessment.IntegrationTests;

/// <summary>Delivery outcomes are logged with ids and a short reason, never with the webhook URL (BL-102).</summary>
[TestFixture]
public sealed class OutboxLoggingTests : OutboxTestBase
{
    private IReadOnlyList<CapturedLogEntry> DeliveryLogs() =>
        [.. Factory.Logs.Entries.Where(e => e.Category == typeof(OutboxDispatcher).FullName)];

    private IEnumerable<CapturedLogEntry> LogsFor(Guid eventId) =>
        DeliveryLogs().Where(e => e.Message.Contains($"EventId={eventId}"));

    [Test, Property("Rule", "BL-102")]
    public async Task ASuccessfulDelivery_IsLoggedAsInformation_WithTheIdsAndTheAttemptNumber()
    {
        var requestId = await CreateRequestAsync(SeededCorporations.ApiKeyA, "ORD-1");
        var eventId = (await SingleEventAsync(requestId)).Id;

        await Dispatcher.RunCycleAsync(CancellationToken.None);

        var entry = LogsFor(eventId).Single();
        Assert.That(entry.Level, Is.EqualTo(LogLevel.Information));
        Assert.That(entry.Message, Does.Contain($"RequestId={requestId}").And.Contain($"CorporationId={SeededCorporations.A}")
            .And.Contain("EventType=AssessmentRequestCreated").And.Contain("Attempt=1"));
    }

    [Test, Property("Rule", "BL-102"), Property("Rule", "BL-93")]
    public async Task AFailedAttempt_IsLoggedAsAWarningWithTheRetryDelay_AndTheLastOneAsAnError()
    {
        var requestId = await CreateRequestAsync(SeededCorporations.ApiKeyA, "ORD-1");
        var eventId = (await SingleEventAsync(requestId)).Id;
        Receiver.For("a").StatusCode = 503;

        for (var failure = 1; failure <= 5; failure++)
        {
            await Dispatcher.RunCycleAsync(CancellationToken.None);
            Advance(TimeSpan.FromMinutes(11));
        }

        var entries = LogsFor(eventId).ToList();
        Assert.That(entries.Select(e => e.Level), Is.EqualTo(new[] { LogLevel.Warning, LogLevel.Warning, LogLevel.Warning, LogLevel.Warning, LogLevel.Error }));
        Assert.That(entries[0].Message, Does.Contain("retry scheduled").And.Contain("Attempt=1").And.Contain("MaxAttempts=5")
            .And.Contain("RetryInSeconds=5").And.Contain("Reason=HTTP 503"));
        Assert.That(entries[4].Message, Does.Contain("failed permanently").And.Contain("Attempt=5").And.Contain("Reason=HTTP 503"));
    }

    [Test, Property("Rule", "BL-102"), Property("Rule", "BL-95")]
    public async Task ARecoveredLease_IsLoggedAsAWarning_BeforeTheEventIsSentAgain()
    {
        var requestId = await CreateRequestAsync(SeededCorporations.ApiKeyA, "ORD-1");
        var eventId = (await SingleEventAsync(requestId)).Id;
        await Store.ClaimAsync(SeededCorporations.A, 1, Factory.Clock.GetUtcNow(), CancellationToken.None); // the worker dies here
        Advance(Policy.LeaseDuration + TimeSpan.FromSeconds(1));

        await Dispatcher.RunCycleAsync(CancellationToken.None);

        var entries = LogsFor(eventId).ToList();
        Assert.That(entries, Has.Count.EqualTo(2));
        Assert.That(entries[0].Level, Is.EqualTo(LogLevel.Warning));
        Assert.That(entries[0].Message, Does.Contain("lease recovered"));
        Assert.That(entries[1].Message, Does.Contain("delivered"));
    }

    [Test, Property("Rule", "BL-102"), Property("Rule", "BL-94")]
    public async Task ACorporationWithoutWebhookUrl_IsLoggedAsNotApplicable()
    {
        var requestId = await CreateRequestAsync(SeededCorporations.ApiKeyA, "ORD-1");
        var eventId = (await SingleEventAsync(requestId)).Id;
        await WebhookTargets.SetAsync(SeededCorporations.A, null);

        await Dispatcher.RunCycleAsync(CancellationToken.None);

        Assert.That(LogsFor(eventId).Single().Message, Does.Contain("needs no delivery"));
    }

    [Test, Property("Rule", "BL-102")]
    public async Task NoDeliveryLogLine_ContainsTheWebhookUrlOrItsHost()
    {
        await CreateRequestAsync(SeededCorporations.ApiKeyA, "ORD-1");
        await CreateRequestAsync(SeededCorporations.ApiKeyB, "ORD-2");
        Receiver.For("a").StatusCode = 500;
        await Dispatcher.RunCycleAsync(CancellationToken.None);
        await WebhookTargets.SetAsync(SeededCorporations.B, "http://127.0.0.1:1/secret-path-token"); // connection error path
        Advance(TimeSpan.FromMinutes(1));
        await Dispatcher.RunCycleAsync(CancellationToken.None);

        var lines = DeliveryLogs();
        Assert.That(lines, Is.Not.Empty);
        Assert.That(lines.Select(l => l.Message), Has.None.Contain("127.0.0.1").And.None.Contain("/hooks/").And.None.Contain("secret-path-token"));
    }
}
