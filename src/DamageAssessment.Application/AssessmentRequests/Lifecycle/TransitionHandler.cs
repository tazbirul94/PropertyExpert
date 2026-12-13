using DamageAssessment.Application.AssessmentRequests.Validation;
using DamageAssessment.Application.Common;
using DamageAssessment.Domain.AssessmentRequests;

namespace DamageAssessment.Application.AssessmentRequests.Lifecycle;

/// <summary>Start, Complete or Cancel an existing request (BL-51, BL-65..BL-67). Order of checks: 404, 428, 412, 413, 400, 409 (BL-89).</summary>
public sealed class TransitionHandler(IAssessmentRequestRepository requests, TimeProvider clock)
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
            var action = JsonFields.ReadEnum<TransitionAction>(document.RootElement, "action", required: true, errors);
            if (action is null)
            {
                return Results.Failure<AssessmentRequest>(AssessmentRequestErrors.ValidationFailed(errors));
            }

            var request = loaded.Value;
            return request.Apply(action.Value, clock.GetUtcNow()) == ChangeResult.Applied
                ? await ChangeGuard.SaveAsync(requests, request, cancellationToken)
                : Results.Failure<AssessmentRequest>(AssessmentRequestErrors.InvalidTransition(request.Status, action.Value));
        }
    }
}
