using DamageAssessment.Domain.AssessmentRequests;

namespace DamageAssessment.Application.AssessmentRequests;

/// <summary>
/// Port to stored requests. Every read is scoped by corporation, so another tenant's request simply does not exist (BL-03).
/// </summary>
public interface IAssessmentRequestRepository
{
    Task<AssessmentRequest?> FindAsync(Guid corporationId, Guid id, CancellationToken cancellationToken);

    Task<AssessmentRequest?> FindByExternalOrderIdAsync(Guid corporationId, string externalOrderId, CancellationToken cancellationToken);

    /// <summary>
    /// Stores the request with its history in one transaction. Returns false, storing nothing, when the corporation already
    /// has a request with this order id: the database's unique index decides, not a prior lookup (BL-45).
    /// </summary>
    Task<bool> TryAddAsync(AssessmentRequest request, CancellationToken cancellationToken);
}
