using DamageAssessment.Application.AssessmentRequests.Validation;
using DamageAssessment.Application.Common;
using DamageAssessment.Application.Corporations;
using DamageAssessment.Domain.AssessmentRequests;

namespace DamageAssessment.Application.AssessmentRequests.Intake;

/// <summary>
/// Intake use case. Order of checks (BL-86, section 10.1): validation first (400), then the idempotency answer
/// (201, 200 or 409). Authentication happened before this is called.
/// </summary>
public sealed class CreateAssessmentRequestHandler(
    ICorporationDirectory corporations,
    IAssessmentRequestRepository requests,
    TimeProvider clock)
{
    public async Task<Result<IntakeOutcome>> HandleAsync(Guid corporationId, ReadOnlyMemory<byte> body, CancellationToken cancellationToken)
    {
        if (!JsonBody.TryParseObject(body, out var document))
        {
            return Results.Failure<IntakeOutcome>(AssessmentRequestErrors.InvalidJson("The body must be a JSON object."));
        }

        using (document)
        {
            var now = clock.GetUtcNow();
            var errors = new List<FieldError>();
            var parsed = IntakeParser.Parse(document.RootElement, DateOnly.FromDateTime(now.UtcDateTime), errors);
            var country = parsed.CountryCode is null
                ? null
                : await corporations.FindCountryAsync(corporationId, parsed.CountryCode, cancellationToken);
            IntakeParser.ValidateCountry(parsed, country, errors);
            if (errors.Count > 0)
            {
                return Results.Failure<IntakeOutcome>(AssessmentRequestErrors.ValidationFailed(errors));
            }

            return await CreateOrReplayAsync(corporationId, parsed.ToIntakeData(), country!, now, cancellationToken);
        }
    }

    private async Task<Result<IntakeOutcome>> CreateOrReplayAsync(
        Guid corporationId, IntakeData intake, CountryRouting country, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var existing = await requests.FindByExternalOrderIdAsync(corporationId, intake.ExternalOrderId, cancellationToken);
        if (existing is not null)
        {
            return Replay(existing, intake);
        }

        var request = AssessmentRequest.Create(Guid.CreateVersion7(now), corporationId, intake, country.Routing, now);
        if (await requests.TryAddAsync(request, cancellationToken))
        {
            return Results.Success(new IntakeOutcome(request, Created: true));
        }

        // Another call stored the same order id between our lookup and our insert; the unique index let exactly one win (BL-45).
        var winner = await requests.FindByExternalOrderIdAsync(corporationId, intake.ExternalOrderId, cancellationToken)
            ?? throw new InvalidOperationException("The order id is taken but the request cannot be read.");
        return Replay(winner, intake);
    }

    private static Result<IntakeOutcome> Replay(AssessmentRequest existing, IntakeData intake) =>
        existing.IsEquivalentTo(intake)
            ? Results.Success(new IntakeOutcome(existing, Created: false))
            : Results.Failure<IntakeOutcome>(AssessmentRequestErrors.ExternalOrderIdConflict(intake.ExternalOrderId));
}
