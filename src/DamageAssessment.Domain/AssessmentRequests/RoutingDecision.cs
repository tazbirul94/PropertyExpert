namespace DamageAssessment.Domain.AssessmentRequests;

/// <summary>The route chosen by <see cref="RoutingPolicy"/> and the rule that decided it (BL-30, BL-32).</summary>
public sealed record RoutingDecision(ReviewRoute Route, RoutingReason Reason);
