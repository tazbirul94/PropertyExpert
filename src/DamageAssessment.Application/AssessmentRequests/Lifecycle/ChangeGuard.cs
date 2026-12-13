using DamageAssessment.Application.Common;
using DamageAssessment.Domain.AssessmentRequests;

namespace DamageAssessment.Application.AssessmentRequests.Lifecycle;

/// <summary>
/// The checks every change of an existing request shares, in the order of section 10.1: 404 (only within the caller's
/// corporation), 428 (no If-Match), 412 (If-Match is not exactly the current ETag, BL-72). The caller then reads the body (413 when
/// too large, BL-89), validates it (400) and checks the status (409).
/// </summary>
internal static class ChangeGuard
{
    public static async Task<Result<AssessmentRequest>> LoadAsync(
        IAssessmentRequestRepository requests, Guid corporationId, Guid id, string? ifMatch, CancellationToken cancellationToken)
    {
        var request = await requests.FindAsync(corporationId, id, cancellationToken);
        if (request is null)
        {
            return Results.Failure<AssessmentRequest>(AssessmentRequestErrors.NotFound());
        }

        if (ifMatch is null)
        {
            return Results.Failure<AssessmentRequest>(AssessmentRequestErrors.PreconditionRequired());
        }

        // Ordinal equality with the quoted version: "*", weak validators, lists and malformed values are all stale.
        return string.Equals(ifMatch, ETag.For(request.Version), StringComparison.Ordinal)
            ? Results.Success(request)
            : Results.Failure<AssessmentRequest>(AssessmentRequestErrors.PreconditionFailed());
    }

    /// <summary>Stores the change; a lost race against another change of the same version is a 412 (BL-71).</summary>
    public static async Task<Result<AssessmentRequest>> SaveAsync(
        IAssessmentRequestRepository requests, AssessmentRequest request, CancellationToken cancellationToken) =>
        await requests.TrySaveChangesAsync(request, cancellationToken)
            ? Results.Success(request)
            : Results.Failure<AssessmentRequest>(AssessmentRequestErrors.PreconditionFailed());
}
