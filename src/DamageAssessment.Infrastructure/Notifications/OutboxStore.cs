using DamageAssessment.Application.Notifications;
using DamageAssessment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DamageAssessment.Infrastructure.Notifications;

/// <summary>
/// Claims and records outbox events. It is a singleton, so every call opens its own scope and DbContext. Mutual exclusion
/// between workers comes from the database: <c>FOR UPDATE SKIP LOCKED</c> while claiming, and the lease token as a
/// concurrency token while recording (Plan decision 9).
/// </summary>
internal sealed class OutboxStore(IServiceScopeFactory scopes, DeliveryPolicy policy) : IOutboxStore
{
    public async Task<IReadOnlyList<Guid>> FindCorporationsWithDueEventsAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.OutboxEvents
            .Where(e => e.Status == OutboxStatus.Pending && e.NextAttemptAtUtc <= now && (e.LeaseUntilUtc == null || e.LeaseUntilUtc < now))
            .Select(e => e.CorporationId)
            .Distinct()
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<OutboxDelivery>> ClaimAsync(Guid corporationId, int max, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // Short transaction: lock the due rows (skipping rows another worker holds), lease them, commit. Delivery happens afterwards.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var due = await db.OutboxEvents
            .FromSql($"""
                SELECT * FROM outbox_events
                WHERE corporation_id = {corporationId} AND status = 'Pending' AND next_attempt_at_utc <= {now}
                  AND (lease_until_utc IS NULL OR lease_until_utc < {now})
                ORDER BY next_attempt_at_utc, id
                LIMIT {max}
                FOR UPDATE SKIP LOCKED
                """)
            .ToListAsync(cancellationToken);
        if (due.Count == 0)
        {
            return [];
        }

        // An old lease on a pending event means its holder never recorded a result (BL-95): reported so it shows in the logs.
        var leases = due.Select(e => (Event: e, Recovered: e.LeaseUntilUtc is not null, Token: e.Claim(now, policy.LeaseDuration))).ToList();
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        // Read at delivery time, not stored on the event: a changed URL applies to events still waiting (BL-101).
        var webhookUrl = await db.Corporations.Where(c => c.Id == corporationId).Select(c => c.WebhookUrl).SingleOrDefaultAsync(cancellationToken);
        return leases
            .Select(l => new OutboxDelivery(l.Event.Id, l.Event.RequestId, l.Event.CorporationId, l.Event.Type, l.Event.OccurredAtUtc, l.Event.Sequence, l.Token, l.Event.FailedAttempts, l.Recovered, webhookUrl))
            .ToList();
    }

    public Task<bool> RecordDeliveredAsync(OutboxDelivery delivery, CancellationToken cancellationToken) =>
        RecordAsync(delivery, (e, token) => e.RecordDelivered(token), cancellationToken);

    public Task<bool> RecordNotApplicableAsync(OutboxDelivery delivery, CancellationToken cancellationToken) =>
        RecordAsync(delivery, (e, token) => e.RecordNotApplicable(token), cancellationToken);

    public Task<bool> RecordFailureAsync(OutboxDelivery delivery, string reason, DateTimeOffset now, CancellationToken cancellationToken) =>
        RecordAsync(delivery, (e, token) => e.RecordFailure(token, reason, now, policy), cancellationToken);

    private async Task<bool> RecordAsync(OutboxDelivery delivery, Func<OutboxEventEntity, Guid, bool> apply, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var entity = await db.OutboxEvents.SingleOrDefaultAsync(e => e.Id == delivery.EventId, cancellationToken);
        if (entity is null || !apply(entity, delivery.LeaseToken))
        {
            return false; // someone else holds the lease now (or the event is finished): discard this result
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false; // the lease was taken between our read and our write
        }
    }
}
