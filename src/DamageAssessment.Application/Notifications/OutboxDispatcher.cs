using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace DamageAssessment.Application.Notifications;

/// <summary>
/// Delivers stored events (BL-92..BL-101). Each corporation is served by its own tasks: a slow or dead webhook can use at
/// most <see cref="DeliveryPolicy.PerCorporationConcurrency"/> slots, and no corporation waits for another's events.
/// Safe with several instances: the store leases rows with SKIP LOCKED and a result needs the lease token; the in-flight
/// set only avoids serving one corporation twice inside this process and is not needed for correctness.
/// Delivery is at-least-once: a crash after the receiver answered but before the result is stored sends the event again.
/// Every outcome is logged with ids only; the webhook URL, the payload and exception text never reach the log.
/// </summary>
public sealed partial class OutboxDispatcher(IOutboxStore store, IWebhookSender sender, TimeProvider clock, DeliveryPolicy policy, ILogger<OutboxDispatcher> logger) : IDisposable
{
    private readonly SemaphoreSlim _globalSlots = new(policy.GlobalConcurrency);
    private readonly ConcurrentDictionary<Guid, byte> _inFlight = new();

    /// <summary>One pass that waits until the corporations it started are done.</summary>
    public async Task RunCycleAsync(CancellationToken cancellationToken) =>
        await Task.WhenAll(await StartCycleAsync(cancellationToken));

    /// <summary>
    /// Finds the corporations with due events that this instance is not already serving and starts serving them. Returns
    /// once they are started, not when they are done, so the worker's next poll never waits behind a slow webhook (BL-96).
    /// </summary>
    public async Task<IReadOnlyList<Task>> StartCycleAsync(CancellationToken cancellationToken)
    {
        var corporations = await store.FindCorporationsWithDueEventsAsync(clock.GetUtcNow(), cancellationToken);
        return [.. corporations.Where(id => _inFlight.TryAdd(id, 0)).Select(id => ServeAsync(id, cancellationToken))];
    }

    private async Task ServeAsync(Guid corporationId, CancellationToken cancellationToken)
    {
        try
        {
            await Task.WhenAll(Enumerable.Range(0, policy.PerCorporationConcurrency).Select(_ => DrainAsync(corporationId, cancellationToken)));
        }
        finally
        {
            _inFlight.TryRemove(corporationId, out _);
        }
    }

    /// <summary>
    /// One delivery slot: claims one due event at a time and delivers it, until nothing is due. The global slot is taken
    /// before claiming, so a lease starts only when the send can start and never runs down while waiting in a queue (BL-100).
    /// </summary>
    private async Task DrainAsync(Guid corporationId, CancellationToken cancellationToken)
    {
        while (true)
        {
            await _globalSlots.WaitAsync(cancellationToken);
            try
            {
                var claimed = await store.ClaimAsync(corporationId, 1, clock.GetUtcNow(), cancellationToken);
                if (claimed.Count == 0)
                {
                    return;
                }

                await DeliverAsync(claimed[0], cancellationToken);
            }
            finally
            {
                _globalSlots.Release();
            }
        }
    }

    private async Task DeliverAsync(OutboxDelivery delivery, CancellationToken cancellationToken)
    {
        if (delivery.LeaseRecovered)
        {
            LogLeaseRecovered(delivery.EventId, delivery.RequestId, delivery.CorporationId, delivery.Type);
        }

        if (delivery.WebhookUrl is null)
        {
            if (await store.RecordNotApplicableAsync(delivery, cancellationToken))
            {
                LogNotApplicable(delivery.EventId, delivery.RequestId, delivery.CorporationId, delivery.Type);
            }
            else
            {
                LogResultDiscarded(delivery.EventId, delivery.RequestId, delivery.CorporationId, delivery.Type);
            }

            return;
        }

        // Shutdown during the send throws here, so an interrupted delivery is never recorded as a failure (BL-93a, BL-95).
        var result = await sender.SendAsync(delivery.WebhookUrl, delivery, cancellationToken);
        var attempt = delivery.FailedAttempts + 1;
        if (result.Succeeded)
        {
            if (await store.RecordDeliveredAsync(delivery, cancellationToken))
            {
                LogDelivered(delivery.EventId, delivery.RequestId, delivery.CorporationId, delivery.Type, attempt);
            }
            else
            {
                LogResultDiscarded(delivery.EventId, delivery.RequestId, delivery.CorporationId, delivery.Type);
            }

            return;
        }

        var reason = result.Error ?? "delivery failed";
        if (!await store.RecordFailureAsync(delivery, reason, clock.GetUtcNow(), cancellationToken))
        {
            LogResultDiscarded(delivery.EventId, delivery.RequestId, delivery.CorporationId, delivery.Type);
        }
        else if (policy.DelayAfterFailure(attempt) is { } delay)
        {
            LogRetryScheduled(delivery.EventId, delivery.RequestId, delivery.CorporationId, delivery.Type, attempt, policy.MaxFailedAttempts, delay.TotalSeconds, reason);
        }
        else
        {
            LogPermanentlyFailed(delivery.EventId, delivery.RequestId, delivery.CorporationId, delivery.Type, attempt, reason);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Outbox event delivered. EventId={EventId} RequestId={RequestId} CorporationId={CorporationId} EventType={EventType} Attempt={Attempt}")]
    private partial void LogDelivered(Guid eventId, Guid requestId, Guid corporationId, string eventType, int attempt);

    [LoggerMessage(Level = LogLevel.Information, Message = "Outbox event needs no delivery, the corporation has no webhook URL. EventId={EventId} RequestId={RequestId} CorporationId={CorporationId} EventType={EventType}")]
    private partial void LogNotApplicable(Guid eventId, Guid requestId, Guid corporationId, string eventType);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Outbox delivery failed, retry scheduled. EventId={EventId} RequestId={RequestId} CorporationId={CorporationId} EventType={EventType} Attempt={Attempt} MaxAttempts={MaxAttempts} RetryInSeconds={RetryInSeconds} Reason={Reason}")]
    private partial void LogRetryScheduled(Guid eventId, Guid requestId, Guid corporationId, string eventType, int attempt, int maxAttempts, double retryInSeconds, string reason);

    [LoggerMessage(Level = LogLevel.Error, Message = "Outbox delivery failed permanently, no attempts left. EventId={EventId} RequestId={RequestId} CorporationId={CorporationId} EventType={EventType} Attempt={Attempt} Reason={Reason}")]
    private partial void LogPermanentlyFailed(Guid eventId, Guid requestId, Guid corporationId, string eventType, int attempt, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Outbox lease recovered, an earlier holder never recorded a result (crash or stall); the event is sent again. EventId={EventId} RequestId={RequestId} CorporationId={CorporationId} EventType={EventType}")]
    private partial void LogLeaseRecovered(Guid eventId, Guid requestId, Guid corporationId, string eventType);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Outbox result discarded, the lease now belongs to another worker. EventId={EventId} RequestId={RequestId} CorporationId={CorporationId} EventType={EventType}")]
    private partial void LogResultDiscarded(Guid eventId, Guid requestId, Guid corporationId, string eventType);

    public void Dispose() => _globalSlots.Dispose();
}
