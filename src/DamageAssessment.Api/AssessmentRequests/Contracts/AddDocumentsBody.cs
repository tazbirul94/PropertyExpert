using DamageAssessment.Domain.AssessmentRequests;

namespace DamageAssessment.Api.AssessmentRequests.Contracts;

/// <summary>Documentation only (Plan decision 13a): body of <c>POST /api/assessment-requests/{id}/documents</c>.</summary>
public sealed record AddDocumentsBody
{
    public required IReadOnlyList<DocumentType> Documents { get; init; }
}
