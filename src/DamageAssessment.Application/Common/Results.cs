namespace DamageAssessment.Application.Common;

/// <summary>Creates <see cref="Result{T}"/> values; static members cannot live on the generic type itself (CA1000).</summary>
public static class Results
{
    public static Result<T> Success<T>(T value) => new(value, null);

    public static Result<T> Failure<T>(AppError error) => new(default, error);
}
