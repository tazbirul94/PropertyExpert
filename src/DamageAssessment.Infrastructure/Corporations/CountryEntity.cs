namespace DamageAssessment.Infrastructure.Corporations;

/// <summary>A country with its currency and default expert-review threshold (BL-10, BL-11).</summary>
public sealed class CountryEntity
{
    public string Code { get; set; } = string.Empty;

    public string Currency { get; set; } = string.Empty;

    public decimal DefaultExpertThreshold { get; set; }
}
