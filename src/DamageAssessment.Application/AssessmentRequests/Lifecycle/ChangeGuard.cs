using System.Text.Json;
using DamageAssessment.Application.AssessmentRequests.Validation;
using DamageAssessment.Application.Common;
using DamageAssessment.Domain.AssessmentRequests;

namespace DamageAssessment.Application.AssessmentRequests.Lifecycle;

/// <summary>
/// The checks every change of an existing request shares, in the order of section 10.1: 404 (only within the caller's
/// corporation), 428 (no If-Match), 412 (If-Match is not exactly the current ETag, BL-72). The caller then reads the body with
/// <see cref="ReadBodyAsync"/> (413 when too large, 400 when not a JSON object, BL-89), validates the fields (400) and checks the
/// status (409).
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

    /// <summary>
    /// Reads the body once the preconditions hold: 413 when it is too large, 400 when it is not a JSON object (BL-89). The caller
    /// owns, and disposes, the returned document.
    /// </summary>
    public static async Task<Result<JsonDocument>> ReadBodyAsync(BodyReader readBody, CancellationToken cancellationToken)
    {
        var body = await readBody(cancellationToken);
        if (body is null)
        {
            return Results.Failure<JsonDocument>(AssessmentRequestErrors.PayloadTooLarge());
        }

        return JsonBody.TryParseObject(body, out var document)
            ? Results.Success(document)
            : Results.Failure<JsonDocument>(AssessmentRequestErrors.InvalidJson("The body must be a JSON object."));
    }

    /// <summary>Stores the change; a lost race against another change of the same version is a 412 (BL-71).</summary>
    public static async Task<Result<AssessmentRequest>> SaveAsync(
        IAssessmentRequestRepository requests, AssessmentRequest request, CancellationToken cancellationToken) =>
        await requests.TrySaveChangesAsync(request, cancellationToken)
            ? Results.Success(request)
            : Results.Failure<AssessmentRequest>(AssessmentRequestErrors.PreconditionFailed());
}
