using DamageAssessment.Application.Notifications;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace DamageAssessment.IntegrationTests;

/// <summary>Tenant-independent delivery and several workers at once (BL-96, BL-100, BL-101).</summary>
[TestFixture]
public sealed class OutboxConcurrencyTests : OutboxTestBase
{
    [Test, Property("Rule", "BL-96"), Property("Rule", "BL-101")]
    public async Task ASlowCorporation_DoesNotDelayAnother()
    {
        var slowRequest = await CreateRequestAsync(SeededCorporations.ApiKeyA, "ORD-SLOW");
        var fastRequest = await CreateRequestAsync(SeededCorporations.ApiKeyB, "ORD-FAST");
        var gate = new TaskCompletionSource();
        Receiver.For("a").Gate = gate.Task; // corporation A's receiver does not answer until released

        var cycle = Dispatcher.RunCycleAsync(CancellationToken.None);
        await Receiver.WaitForHitsAsync("a", 1);
        await Receiver.WaitForHitsAsync("b", 1);

        // B finished while A is still waiting for its answer.
        Assert.That(cycle.IsCompleted, Is.False);
        Assert.That((await SingleEventAsync(fastRequest)).Status, Is.EqualTo("Delivered"));
        Assert.That((await SingleEventAsync(slowRequest)).Status, Is.EqualTo("Pending"));

        gate.SetResult();
        await cycle;
        Assert.That((await SingleEventAsync(slowRequest)).Status, Is.EqualTo("Delivered"));
    }

    [Test, Property("Rule", "BL-96"), Property("Rule", "BL-101")]
    public async Task AFailingCorporationsRetrySchedule_NeverDelaysAnother()
    {
        var failing = await CreateRequestAsync(SeededCorporations.ApiKeyA, "ORD-A");
        Receiver.For("a").StatusCode = 500;
        await Dispatcher.RunCycleAsync(CancellationToken.None); // A fails and waits 5 s

        var later = await CreateRequestAsync(SeededCorporations.ApiKeyB, "ORD-B");
        await Dispatcher.RunCycleAsync(CancellationToken.None);

        Assert.That((await SingleEventAsync(later)).Status, Is.EqualTo("Delivered"));
        Assert.That((await SingleEventAsync(failing)).FailedAttempts, Is.EqualTo(1));
    }

    [Test, Property("Rule", "BL-101")]
    public async Task OneCorporation_NeverHasMoreThanTheCapOfDeliveriesOpenAtOnce_AndStillDrainsItsBacklog()
    {
        for (var i = 0; i < 7; i++)
        {
            await CreateRequestAsync(SeededCorporations.ApiKeyA, $"ORD-{i}");
        }

        Receiver.For("a").Delay = TimeSpan.FromMilliseconds(150);

        await Dispatcher.RunCycleAsync(CancellationToken.None);

        Assert.That(Receiver.Hits, Has.Count.EqualTo(7));
        Assert.That(Receiver.MaxConcurrent, Is.EqualTo(Policy.PerCorporationConcurrency));
        Assert.That((await OutboxRows.ReadAsync()).Select(r => r.Status), Is.All.EqualTo("Delivered"));
    }

    [Test, Property("Rule", "BL-100"), Property("Rule", "BL-92")]
    public async Task TwoDispatchers_RunningAtOnce_DeliverEveryEventExactlyOnce()
    {
        for (var i = 0; i < 12; i++)
        {
            await CreateRequestAsync(i % 2 == 0 ? SeededCorporations.ApiKeyA : SeededCorporations.ApiKeyB, $"ORD-{i}");
        }

        Receiver.For("a").Delay = TimeSpan.FromMilliseconds(50);
        Receiver.For("b").Delay = TimeSpan.FromMilliseconds(50);
        // A second worker instance: its own dispatcher over the same database and clock.
        using var second = new OutboxDispatcher(Store, Factory.Services.GetRequiredService<IWebhookSender>(), Factory.Clock, Policy,
            Factory.Services.GetRequiredService<ILogger<OutboxDispatcher>>());

        await Task.WhenAll(Dispatcher.RunCycleAsync(CancellationToken.None), second.RunCycleAsync(CancellationToken.None));

        var stored = await OutboxRows.ReadAsync();
        Assert.That(stored, Has.Count.EqualTo(12));
        Assert.That(stored.Select(r => r.Status), Is.All.EqualTo("Delivered"));
        Assert.That(Receiver.Hits.Select(h => h.EventId), Is.Unique);
        Assert.That(Receiver.Hits.Select(h => h.EventId), Is.EquivalentTo(stored.Select(r => r.Id)));
    }

    [Test, Property("Rule", "BL-101")]
    public async Task AllCorporations_TogetherNeverExceedTheGlobalCap()
    {
        for (var i = 0; i < 3; i++)
        {
            await CreateRequestAsync(SeededCorporations.ApiKeyA, $"ORD-A{i}");
            await CreateRequestAsync(SeededCorporations.ApiKeyB, $"ORD-B{i}");
        }

        Receiver.For("a").Delay = TimeSpan.FromMilliseconds(100);
        Receiver.For("b").Delay = TimeSpan.FromMilliseconds(100);
        using var capped = new OutboxDispatcher(Store, Factory.Services.GetRequiredService<IWebhookSender>(), Factory.Clock,
            new DeliveryPolicy { GlobalConcurrency = 3, PerCorporationConcurrency = 2 }, Factory.Services.GetRequiredService<ILogger<OutboxDispatcher>>());

        await capped.RunCycleAsync(CancellationToken.None);

        Assert.That(Receiver.Hits, Has.Count.EqualTo(6));
        Assert.That(Receiver.MaxConcurrent, Is.EqualTo(3));
    }
}
