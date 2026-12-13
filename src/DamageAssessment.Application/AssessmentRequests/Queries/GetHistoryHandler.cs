using DamageAssessment.Application.Common;
using DamageAssessment.Domain.AssessmentRequests;

namespace DamageAssessment.Application.AssessmentRequests.Queries;

/// <summary>The audit entries of one request, oldest first (BL-76). Ordered by version, never by time (BL-79).</summary>
public sealed class GetHistoryHandler(IAssessmentRequestRepository requests)
{
    public async Task<Result<IReadOnlyList<HistoryEntry>>> HandleAsync(Guid corporationId, Guid id, CancellationToken cancellationToken)
    {
        var request = await requests.FindAsync(corporationId, id, cancellationToken);
        return request is null
            ? Results.Failure<IReadOnlyList<HistoryEntry>>(AssessmentRequestErrors.NotFound())
            : Results.Success<IReadOnlyList<HistoryEntry>>([.. request.History.OrderBy(h => h.Version)]);
    }
}
