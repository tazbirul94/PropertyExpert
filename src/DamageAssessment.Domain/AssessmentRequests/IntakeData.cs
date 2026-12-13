namespace DamageAssessment.Domain.AssessmentRequests;

/// <summary>Validated intake data. Syntax and configuration checks happen before (Application).</summary>
public sealed record IntakeData(
    string ExternalOrderId,
    string CountryCode,
    string Currency,
    decimal EstimatedDamageAmount,
    DamageType DamageType,
    DateOnly IncidentDate,
    bool IsEmergency,
    IReadOnlyList<DocumentType> Documents);
