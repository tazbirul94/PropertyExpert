namespace DamageAssessment.Domain.AssessmentRequests;

/// <summary>Why a history entry was written (BL-77).</summary>
public enum AuditTrigger { Created, DocumentsAdded, Started, Completed, Cancelled }
