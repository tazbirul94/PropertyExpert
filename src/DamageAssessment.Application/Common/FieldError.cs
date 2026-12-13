namespace DamageAssessment.Application.Common;

/// <summary>One failing input field and why (BL-20: all of them are returned together).</summary>
public sealed record FieldError(string Field, string Message);
