using DamageAssessment.Domain.AssessmentRequests;

namespace DamageAssessment.Api.AssessmentRequests.Contracts;

/// <summary>
/// Documentation only (Plan decision 13a): request bodies are parsed by hand into an all-errors collector, so the
/// OpenAPI generator cannot see them. This type is never used for binding; it only feeds the document.
/// </summary>
public sealed record CreateAssessmentRequestBody
{
    public required string ExternalOrderId { get; init; }

    public required string CountryCode { get; init; }

    public required string Currency { get; init; }

    public required decimal EstimatedDamageAmount { get; init; }

    public required DamageType DamageType { get; init; }

    public required DateOnly IncidentDate { get; init; }

    public bool? IsEmergency { get; init; }

    public IReadOnlyList<DocumentType>? Documents { get; init; }
}
