using DamageAssessment.Application.AssessmentRequests;
using DamageAssessment.Domain.AssessmentRequests;
using DamageAssessment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace DamageAssessment.Infrastructure.AssessmentRequests;

internal sealed class AssessmentRequestRepository(AppDbContext db) : IAssessmentRequestRepository
{
    public Task<AssessmentRequest?> FindAsync(Guid corporationId, Guid id, CancellationToken cancellationToken) =>
        db.AssessmentRequests.SingleOrDefaultAsync(r => r.CorporationId == corporationId && r.Id == id, cancellationToken);

    public Task<AssessmentRequest?> FindByExternalOrderIdAsync(Guid corporationId, string externalOrderId, CancellationToken cancellationToken) =>
        db.AssessmentRequests.SingleOrDefaultAsync(
            r => r.CorporationId == corporationId && r.ExternalOrderId == externalOrderId, cancellationToken);

    public async Task<bool> TryAddAsync(AssessmentRequest request, CancellationToken cancellationToken)
    {
        db.AssessmentRequests.Add(request);
        try
        {
            // One SaveChanges is one transaction: the request and its history row, or neither.
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException ex) when (IsDuplicateOrderId(ex))
        {
            // The failed entity must not stay tracked, or the caller's next read in this scope would see it.
            db.ChangeTracker.Clear();
            return false;
        }
    }

    private static bool IsDuplicateOrderId(DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } violation
        && violation.ConstraintName == AssessmentRequestConfiguration.ExternalOrderIdIndexName;
}
