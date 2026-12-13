namespace DamageAssessment.Domain.AssessmentRequests;

/// <summary>How a request is reviewed (BL-30). Part of the public contract: serialized by name.</summary>
public enum ReviewRoute { ExpertReview, AutomaticReview, ManualReview }
