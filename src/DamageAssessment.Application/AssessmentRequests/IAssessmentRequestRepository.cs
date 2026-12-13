using DamageAssessment.Application.AssessmentRequests.Validation;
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
    /// Stores the request with its history and its creation event in one transaction. Returns false, storing nothing, when the corporation already
    /// has a request with this order id: the database's unique index decides, not a prior lookup (BL-45).
    /// </summary>
    Task<bool> TryAddAsync(AssessmentRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Stores the changes made to a request loaded through this repository (new version, history, and the event of a status
    /// change) in one transaction. Returns false, storing nothing, when another call changed the same version first: the
    /// database's version check decides, so exactly one of two parallel changes wins (BL-71).
    /// </summary>
    Task<bool> TrySaveChangesAsync(AssessmentRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// One page of the corporation's requests, newest first, ordered by (creation time, id) descending, which is a total order: requests
    /// created at the same instant never swap places between calls. Returns at most <c>PageSize + 1</c> items; the extra one only tells
    /// the caller that another page exists. The items are read-only snapshots, not meant to be changed.
    /// </summary>
    Task<IReadOnlyList<AssessmentRequest>> ListAsync(Guid corporationId, RequestFilter filter, CancellationToken cancellationToken);
}
