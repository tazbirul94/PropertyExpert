namespace DamageAssessment.Application.Common;

/// <summary>An expected failure: a stable machine-readable <see cref="Code"/> (BL-88), a message and optional field errors.</summary>
public sealed record AppError(string Code, ErrorKind Kind, string Message, IReadOnlyList<FieldError>? Fields = null);
