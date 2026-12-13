namespace DamageAssessment.Domain.AssessmentRequests;

/// <summary>The rule that decided the route (BL-33).</summary>
public enum RoutingReason
{
    Emergency,
    AmountAtOrAboveThreshold,
    DamageTypeRequiresExpert,
    RequiredDocumentsPresent,
    RequiredDocumentsMissing,
    LateDocumentsCompleted,
}
