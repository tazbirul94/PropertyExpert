namespace DamageAssessment.Application.Notifications;

/// <summary>Outcome of one HTTP attempt. The error text never contains the URL or the payload.</summary>
public readonly record struct DeliveryResult(bool Succeeded, string? Error)
{
    public static DeliveryResult Success { get; } = new(true, null);

    public static DeliveryResult Failure(string error) => new(false, error);
}
