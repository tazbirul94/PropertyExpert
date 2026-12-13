using DamageAssessment.Application.AssessmentRequests;
using DamageAssessment.Domain.AssessmentRequests;
using DamageAssessment.Infrastructure.Notifications;
using DamageAssessment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace DamageAssessment.Infrastructure.AssessmentRequests;

internal sealed class AssessmentRequestRepository(AppDbContext db) : IAssessmentRequestRepository
{
    private const string HistoryKeyName = "PK_assessment_request_history";
    private const string OutboxSequenceIndexName = OutboxEventConfiguration.SequenceIndexName;

    public Task<AssessmentRequest?> FindAsync(Guid corporationId, Guid id, CancellationToken cancellationToken) =>
        db.AssessmentRequests.SingleOrDefaultAsync(r => r.CorporationId == corporationId && r.Id == id, cancellationToken);

    public Task<AssessmentRequest?> FindByExternalOrderIdAsync(Guid corporationId, string externalOrderId, CancellationToken cancellationToken) =>
        db.AssessmentRequests.SingleOrDefaultAsync(
            r => r.CorporationId == corporationId && r.ExternalOrderId == externalOrderId, cancellationToken);

    public async Task<bool> TryAddAsync(AssessmentRequest request, CancellationToken cancellationToken)
    {
        db.AssessmentRequests.Add(request);
        return await TrySaveAsync(request, IsDuplicateOrderId, cancellationToken);
    }

    public Task<bool> TrySaveChangesAsync(AssessmentRequest request, CancellationToken cancellationToken) =>
        TrySaveAsync(request, IsLostRace, cancellationToken);

    // The single place that stores a change: request, history rows and outbox events leave in one SaveChanges, so one
    // transaction (BL-91). Every history entry that changed the status needs an event (BL-90).
    private async Task<bool> TrySaveAsync(
        AssessmentRequest request, Func<DbUpdateException, bool> isExpectedLoss, CancellationToken cancellationToken)
    {
        db.ChangeTracker.DetectChanges();
        var newEntries = db.ChangeTracker.Entries<HistoryEntry>()
            .Where(e => e.State == EntityState.Added)
            .Select(e => e.Entity)
            .Where(h => h.StatusChanged)
            .ToList(); // materialised: adding events below changes the tracker being enumerated
        foreach (var entry in newEntries)
        {
            db.OutboxEvents.Add(ToEvent(request, entry));
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (Exception ex) when (ex is DbUpdateConcurrencyException || (ex is DbUpdateException update && isExpectedLoss(update)))
        {
            // The failed entities must not stay tracked, or the caller's next read in this scope would see them.
            db.ChangeTracker.Clear();
            return false;
        }
    }

    private static OutboxEventEntity ToEvent(AssessmentRequest request, HistoryEntry entry) => new()
    {
        Id = Guid.CreateVersion7(entry.OccurredAtUtc),
        RequestId = request.Id,
        CorporationId = request.CorporationId,
        Type = entry.Trigger == AuditTrigger.Created ? OutboxEventTypes.Created : OutboxEventTypes.StatusChanged,
        OccurredAtUtc = entry.OccurredAtUtc,
        Sequence = entry.Version,
        Status = OutboxStatus.Pending,
        NextAttemptAtUtc = entry.OccurredAtUtc,
    };

    private static bool IsDuplicateOrderId(DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } violation
        && violation.ConstraintName == AssessmentRequestConfiguration.ExternalOrderIdIndexName;

    // Two writers on one version fail either at the UPDATE version check (DbUpdateConcurrencyException) or at the duplicate
    // (request_id, version) history key; the outbox key is the same collision seen from the event table (Plan decision 2).
    private static bool IsLostRace(DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: HistoryKeyName or OutboxSequenceIndexName };
}
