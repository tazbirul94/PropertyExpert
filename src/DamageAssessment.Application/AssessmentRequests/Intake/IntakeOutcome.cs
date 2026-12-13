using DamageAssessment.Domain.AssessmentRequests;

namespace DamageAssessment.Application.AssessmentRequests.Intake;

/// <summary>The request an intake call ended with, and whether this call created it (201) or found it again (200).</summary>
public sealed record IntakeOutcome(AssessmentRequest Request, bool Created);
