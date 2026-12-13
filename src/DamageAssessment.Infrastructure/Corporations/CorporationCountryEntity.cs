namespace DamageAssessment.Infrastructure.Corporations;

/// <summary>A country a corporation is configured for, with an optional threshold override (BL-12).</summary>
public sealed class CorporationCountryEntity
{
    public Guid CorporationId { get; set; }

    public string CountryCode { get; set; } = string.Empty;

    public decimal? ExpertThresholdOverride { get; set; }
}
