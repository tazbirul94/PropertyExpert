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

        var body = await readBody(cancellationToken);
        if (body is null)
        {
            return Results.Failure<AssessmentRequest>(AssessmentRequestErrors.PayloadTooLarge());
        }

        if (!JsonBody.TryParseObject(body, out var document))
        {
            return Results.Failure<AssessmentRequest>(AssessmentRequestErrors.InvalidJson("The body must be a JSON object."));
        }

        using (document)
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
