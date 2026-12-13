namespace DamageAssessment.Infrastructure.Corporations;

/// <summary>A damage type that always needs an expert for one corporation (BL-13).</summary>
public sealed class CorporationExpertDamageTypeEntity
{
    public Guid CorporationId { get; set; }

    public string DamageType { get; set; } = string.Empty;
}
