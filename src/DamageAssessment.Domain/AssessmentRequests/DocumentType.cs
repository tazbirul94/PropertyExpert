namespace DamageAssessment.Domain.AssessmentRequests;

/// <summary>Kind of document attached to a request. Part of the public contract (BL-20): serialized by name, case-sensitive.</summary>
public enum DocumentType { Invoice, CostEstimate, DamagePhoto, Other }
