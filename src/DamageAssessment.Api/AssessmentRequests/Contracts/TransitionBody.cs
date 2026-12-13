using DamageAssessment.Domain.AssessmentRequests;

namespace DamageAssessment.Api.AssessmentRequests.Contracts;

/// <summary>Documentation only (Plan decision 13a): body of <c>POST /api/assessment-requests/{id}/transitions</c>.</summary>
public sealed record TransitionBody
{
    public required TransitionAction Action { get; init; }
}
