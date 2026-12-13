namespace DamageAssessment.Domain.AssessmentRequests;

// Values are part of the public contract (docs/business-logic.md); they are serialized by name.

public enum DamageType { Water, Fire, Storm, Glass, Other }

public enum DocumentType { Invoice, CostEstimate, DamagePhoto, Other }

public enum ReviewRoute { ExpertReview, AutomaticReview, ManualReview }

public enum AssessmentStatus { AwaitingDocuments, Open, InReview, Completed, Cancelled }

public enum TransitionAction { Start, Complete, Cancel }

/// <summary>What a ManualReview request still lacks (BL-31, BL-34).</summary>
public enum MissingDocument { DamagePhoto, InvoiceOrCostEstimate }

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

/// <summary>Why a history entry was written (BL-77).</summary>
public enum AuditTrigger { Created, DocumentsAdded, Started, Completed, Cancelled }
