namespace DamageAssessment.Domain.AssessmentRequests;

/// <summary>Lifecycle status (BL-50, BL-51). Part of the public contract: serialized by name.</summary>
public enum AssessmentStatus { AwaitingDocuments, Open, InReview, Completed, Cancelled }
