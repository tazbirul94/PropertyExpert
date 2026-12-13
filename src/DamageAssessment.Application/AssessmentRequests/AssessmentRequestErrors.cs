using DamageAssessment.Application.Common;

namespace DamageAssessment.Application.AssessmentRequests;

/// <summary>The expected failures of the assessment-request use cases (BL-88).</summary>
internal static class AssessmentRequestErrors
{
    public static AppError InvalidJson(string message) => new(ErrorCodes.InvalidJson, ErrorKind.Validation, message);

    public static AppError ValidationFailed(IReadOnlyList<FieldError> fields) =>
        new(ErrorCodes.ValidationFailed, ErrorKind.Validation, "The request is invalid. See errors for every failing field.", fields);

    public static AppError ExternalOrderIdConflict(string externalOrderId) =>
        new(
            ErrorCodes.ExternalOrderIdConflict,
            ErrorKind.Conflict,
            $"An assessment request with externalOrderId '{externalOrderId}' already exists with different data.");

    // The same answer for an unknown id and another corporation's id, so nothing reveals that the id exists (BL-03).
    public static AppError NotFound() => new(ErrorCodes.NotFound, ErrorKind.NotFound, "The assessment request was not found.");
}
