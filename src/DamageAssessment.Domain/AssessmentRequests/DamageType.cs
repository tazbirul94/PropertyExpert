namespace DamageAssessment.Domain.AssessmentRequests;

/// <summary>Kind of damage. Part of the public contract (BL-20): serialized by name, case-sensitive.</summary>
public enum DamageType { Water, Fire, Storm, Glass, Other }
