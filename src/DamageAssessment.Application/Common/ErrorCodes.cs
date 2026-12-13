namespace DamageAssessment.Application.Common;

/// <summary>Stable machine-readable error codes of the API (BL-87, BL-88). Part of the public contract: never rename.</summary>
public static class ErrorCodes
{
    public const string InvalidJson = "invalid_json";
    public const string ValidationFailed = "validation_failed";
    public const string Unauthorized = "unauthorized";
    public const string NotFound = "not_found";
    public const string ExternalOrderIdConflict = "external_order_id_conflict";
    public const string InvalidTransition = "invalid_transition";
    public const string DocumentsNotAllowed = "documents_not_allowed";
    public const string PreconditionRequired = "precondition_required";
    public const string PreconditionFailed = "precondition_failed";
    public const string InvalidFilter = "invalid_filter";
    public const string PayloadTooLarge = "payload_too_large";

    /// <summary>Unexpected failure (500). Never carries internal details.</summary>
    public const string InternalError = "internal_error";

    /// <summary>Any other status produced by the framework (405, 415, ...).</summary>
    public const string Error = "error";
}
