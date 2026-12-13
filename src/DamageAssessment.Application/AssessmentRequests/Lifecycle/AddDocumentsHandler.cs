using DamageAssessment.Application.AssessmentRequests.Validation;
using DamageAssessment.Application.Common;
using DamageAssessment.Domain.AssessmentRequests;

namespace DamageAssessment.Application.AssessmentRequests.Lifecycle;

/// <summary>Adds documents to an existing request (BL-60..BL-64). Order of checks: 404, 428, 412, 413, 400, 409 (BL-89).</summary>
public sealed class AddDocumentsHandler(IAssessmentRequestRepository requests, TimeProvider clock)
{
    public async Task<Result<AssessmentRequest>> HandleAsync(
        Guid corporationId, Guid id, string? ifMatch, BodyReader readBody, CancellationToken cancellationToken)
    {
        var loaded = await ChangeGuard.LoadAsync(requests, corporationId, id, ifMatch, cancellationToken);
        if (!loaded.IsSuccess)
        {
            return loaded;
        }

        var parsed = await ChangeGuard.ReadBodyAsync(readBody, cancellationToken);
        if (!parsed.IsSuccess)
        {
            return Results.Failure<AssessmentRequest>(parsed.Error);
        }

        using (var document = parsed.Value)
        {
            var errors = new List<FieldError>();
            var documents = DocumentList.Read(document.RootElement, required: true, errors);
            if (errors.Count > 0)
            {
                return Results.Failure<AssessmentRequest>(AssessmentRequestErrors.ValidationFailed(errors));
            }

            var request = loaded.Value;
            var outcome = request.AddDocuments(documents, clock.GetUtcNow());
            return outcome switch
            {
                ChangeResult.Applied => await ChangeGuard.SaveAsync(requests, request, cancellationToken),
                ChangeResult.DocumentLimitExceeded => Results.Failure<AssessmentRequest>(AssessmentRequestErrors.DocumentLimitExceeded()),
                _ => Results.Failure<AssessmentRequest>(AssessmentRequestErrors.DocumentsNotAllowed(request.Status)),
            };
        }
    }
}
