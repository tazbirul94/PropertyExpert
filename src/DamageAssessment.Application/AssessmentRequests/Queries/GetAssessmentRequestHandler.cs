using DamageAssessment.Application.Common;
using DamageAssessment.Domain.AssessmentRequests;

namespace DamageAssessment.Application.AssessmentRequests.Queries;

public sealed class GetAssessmentRequestHandler(IAssessmentRequestRepository requests)
{
    public async Task<Result<AssessmentRequest>> HandleAsync(Guid corporationId, Guid id, CancellationToken cancellationToken)
    {
        var request = await requests.FindAsync(corporationId, id, cancellationToken);
        return request is null
            ? Results.Failure<AssessmentRequest>(AssessmentRequestErrors.NotFound())
            : Results.Success(request);
    }
}
