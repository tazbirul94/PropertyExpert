using DamageAssessment.Application.Common;
using DamageAssessment.Domain.AssessmentRequests;

namespace DamageAssessment.Application.AssessmentRequests;

/// <summary>The expected failures of the assessment-request use cases (BL-88).</summary>
internal static class AssessmentRequestErrors
{
    public static AppError InvalidJson(string message) => new(ErrorCodes.InvalidJson, ErrorKind.Validation, message);

    public static AppError ValidationFailed(IReadOnlyList<FieldError> fields) =>
        new(ErrorCodes.ValidationFailed, ErrorKind.Validation, "The request is invalid. See errors for every failing field.", fields);

    // Query-string problems have their own code; body problems stay validation_failed (BL-88).
    public static AppError InvalidFilter(IReadOnlyList<FieldError> fields) =>
        new(ErrorCodes.InvalidFilter, ErrorKind.Validation, "A query parameter is invalid. See errors for every failing parameter.", fields);

    public static AppError ExternalOrderIdConflict(string externalOrderId) =>
        new(
            ErrorCodes.ExternalOrderIdConflict,
            ErrorKind.Conflict,
            $"An assessment request with externalOrderId '{externalOrderId}' already exists with different data.");

    // The same answer for an unknown id and another corporation's id, so nothing reveals that the id exists (BL-03).
    public static AppError NotFound() => new(ErrorCodes.NotFound, ErrorKind.NotFound, "The assessment request was not found.");

    public static AppError PreconditionRequired() =>
        new(ErrorCodes.PreconditionRequired, ErrorKind.PreconditionRequired, "The If-Match header is required: send the ETag of the request.");

    public static AppError PreconditionFailed() =>
        new(ErrorCodes.PreconditionFailed, ErrorKind.PreconditionFailed, "The If-Match value is stale: the request was changed. Read it again and retry.");

    public static AppError InvalidTransition(AssessmentStatus status, TransitionAction action) =>
        new(ErrorCodes.InvalidTransition, ErrorKind.Conflict, $"The action {action} is not allowed while the request is {status}.");

    public static AppError DocumentsNotAllowed(AssessmentStatus status) =>
        new(ErrorCodes.DocumentsNotAllowed, ErrorKind.Conflict, $"Documents cannot be added while the request is {status}.");

    public static AppError DocumentLimitExceeded() =>
        ValidationFailed([new FieldError("documents", $"A request holds at most {AssessmentRequest.MaxDocuments} documents in total.")]);

    public static AppError PayloadTooLarge() =>
        new(ErrorCodes.PayloadTooLarge, ErrorKind.PayloadTooLarge, "The request body is too large.");
}
