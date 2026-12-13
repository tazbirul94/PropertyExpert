namespace DamageAssessment.Domain.AssessmentRequests;

/// <summary>Outcome of a change attempt. Rejections leave the request untouched.</summary>
public enum ChangeResult
{
    Applied,

    /// <summary>The current status does not allow this trigger (409, BL-51, BL-61, BL-66).</summary>
    NotAllowedInStatus,

    /// <summary>More than <see cref="AssessmentRequest.MaxDocuments"/> documents in total (400, BL-60).</summary>
    DocumentLimitExceeded,
}
