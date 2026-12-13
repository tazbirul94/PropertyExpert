using DamageAssessment.Domain.AssessmentRequests;

namespace DamageAssessment.Application.AssessmentRequests.Validation;

/// <summary>
/// The intake body after syntax checks. Fields that failed are null; <see cref="ToIntakeData"/> is only valid when no error
/// was reported. Documents keep the order given, duplicates included.
/// </summary>
public sealed record ParsedIntake(
    string? ExternalOrderId,
    string? CountryCode,
    string? Currency,
    decimal? EstimatedDamageAmount,
    DamageType? DamageType,
    DateOnly? IncidentDate,
    bool IsEmergency,
    IReadOnlyList<DocumentType> Documents)
{
    public IntakeData ToIntakeData() => new(
        ExternalOrderId!,
        CountryCode!,
        Currency!,
        EstimatedDamageAmount!.Value,
        DamageType!.Value,
        IncidentDate!.Value,
        IsEmergency,
        Documents);
}
