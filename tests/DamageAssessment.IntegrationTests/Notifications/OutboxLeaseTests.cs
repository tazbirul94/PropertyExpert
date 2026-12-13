namespace DamageAssessment.IntegrationTests;

/// <summary>Leases: a claim is not an attempt, a crash loses nothing, a stale holder cannot write a result (BL-93a, BL-95, BL-100).</summary>
[TestFixture]
public sealed class OutboxLeaseTests : OutboxTestBase
{
    [Test, Property("Rule", "BL-93a"), Property("Rule", "BL-100")]
    public async Task Claim_TakesALease_WithoutCountingAnAttempt_AndHidesTheEventFromOthers()
    {
        var requestId = await CreateRequestAsync(SeededCorporations.ApiKeyA, "ORD-1");

        var claimed = await Store.ClaimAsync(SeededCorporations.A, 5, Factory.Clock.GetUtcNow(), CancellationToken.None);
        var second = await Store.ClaimAsync(SeededCorporations.A, 5, Factory.Clock.GetUtcNow(), CancellationToken.None);
        await Dispatcher.RunCycleAsync(CancellationToken.None);

        var row = await SingleEventAsync(requestId);
        Assert.That(claimed, Has.Count.EqualTo(1));
        Assert.That(claimed[0].LeaseToken, Is.EqualTo(row.LeaseToken));
        Assert.That(second, Is.Empty);
        Assert.That(Receiver.Hits, Is.Empty, "a leased event is not delivered by another cycle");
        Assert.That(row.ClaimCount, Is.EqualTo(1));
        Assert.That(row.FailedAttempts, Is.EqualTo(0));
    }

    [Test, Property("Rule", "BL-95"), Property("Rule", "BL-100"), Property("Rule", "BL-93a")]
    public async Task ACrashedWorkersEvent_IsClaimedAgainAfterTheLeaseExpires_WithoutConsumingAnAttempt()
    {
        var requestId = await CreateRequestAsync(SeededCorporations.ApiKeyA, "ORD-1");
        await Store.ClaimAsync(SeededCorporations.A, 5, Factory.Clock.GetUtcNow(), CancellationToken.None); // the worker dies here

        Advance(Policy.LeaseDuration + TimeSpan.FromSeconds(1));
        await Dispatcher.RunCycleAsync(CancellationToken.None);

        var row = await SingleEventAsync(requestId);
        Assert.That(row.Status, Is.EqualTo("Delivered"));
        Assert.That(row.FailedAttempts, Is.EqualTo(0));
        Assert.That(row.ClaimCount, Is.EqualTo(2));
        Assert.That(Receiver.Hits, Has.Count.EqualTo(1));
    }

    [Test, Property("Rule", "BL-100")]
    public async Task ALateResult_FromAnExpiredLease_IsRejected_AndTheNewHoldersResultStands()
    {
        var requestId = await CreateRequestAsync(SeededCorporations.ApiKeyA, "ORD-1");
        var now = Factory.Clock.GetUtcNow();
        var stale = (await Store.ClaimAsync(SeededCorporations.A, 5, now, CancellationToken.None)).Single();
        Advance(Policy.LeaseDuration + TimeSpan.FromSeconds(1));
        var current = (await Store.ClaimAsync(SeededCorporations.A, 5, Factory.Clock.GetUtcNow(), CancellationToken.None)).Single();

        var lateDelivered = await Store.RecordDeliveredAsync(stale, CancellationToken.None);
        var lateFailure = await Store.RecordFailureAsync(stale, "late", Factory.Clock.GetUtcNow(), CancellationToken.None);
        var lateNotApplicable = await Store.RecordNotApplicableAsync(stale, CancellationToken.None);

        var untouched = await SingleEventAsync(requestId);
        Assert.That(new[] { lateDelivered, lateFailure, lateNotApplicable }, Is.All.False);
        Assert.That(untouched.Status, Is.EqualTo("Pending"));
        Assert.That(untouched.FailedAttempts, Is.EqualTo(0));
        Assert.That(untouched.LeaseToken, Is.EqualTo(current.LeaseToken));

        Assert.That(await Store.RecordDeliveredAsync(current, CancellationToken.None), Is.True);
        Assert.That((await SingleEventAsync(requestId)).Status, Is.EqualTo("Delivered"));
        Assert.That(await Store.RecordFailureAsync(current, "again", Factory.Clock.GetUtcNow(), CancellationToken.None), Is.False, "a finished event takes no more results");
    }

    [Test, Property("Rule", "BL-93a"), Property("Rule", "BL-95")]
    public async Task Shutdown_DuringASend_RecordsNoFailure_AndTheEventIsDeliveredLater()
    {
        var requestId = await CreateRequestAsync(SeededCorporations.ApiKeyA, "ORD-1");
        var gate = new TaskCompletionSource();
        Receiver.For("a").Gate = gate.Task;
        using var shutdown = new CancellationTokenSource();

        var cycle = Dispatcher.RunCycleAsync(shutdown.Token);
        await Receiver.WaitForHitsAsync("a", 1);
        await shutdown.CancelAsync();
        Assert.ThrowsAsync<TaskCanceledException>(async () => await cycle);
        gate.SetResult();

        var interrupted = await SingleEventAsync(requestId);
        Assert.That(interrupted.Status, Is.EqualTo("Pending"));
        Assert.That(interrupted.FailedAttempts, Is.EqualTo(0));

        Advance(Policy.LeaseDuration + TimeSpan.FromSeconds(1));
        await Dispatcher.RunCycleAsync(CancellationToken.None);
        Assert.That((await SingleEventAsync(requestId)).Status, Is.EqualTo("Delivered"));
    }
}
