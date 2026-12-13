namespace DamageAssessment.Application.Common;

/// <summary>Success value or <see cref="AppError"/>; expected failures are never exceptions (Plan decision 4). Create with <see cref="Results"/>.</summary>
public sealed class Result<T>
{
    private readonly T? _value;
    private readonly AppError? _error;

    internal Result(T? value, AppError? error)
    {
        _value = value;
        _error = error;
    }

    public bool IsSuccess => _error is null;

    public T Value => _error is null ? _value! : throw new InvalidOperationException("A failed result has no value.");

    public AppError Error => _error ?? throw new InvalidOperationException("A successful result has no error.");
}
