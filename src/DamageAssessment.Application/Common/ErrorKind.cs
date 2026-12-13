namespace DamageAssessment.Application.Common;

/// <summary>What went wrong, independent of HTTP; the Api maps each kind to a status code.</summary>
public enum ErrorKind
{
    Validation,
    NotFound,
    Conflict,
    PreconditionRequired,
    PreconditionFailed,
    PayloadTooLarge,
}
