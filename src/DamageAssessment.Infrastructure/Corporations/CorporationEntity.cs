namespace DamageAssessment.Infrastructure.Corporations;

/// <summary>A tenant. Tenant configuration lives in the database (BL-16): plain rows, changed with SQL, never with a deploy.</summary>
public sealed class CorporationEntity
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>SHA-256 (lower-case hex) of the API key; the key itself is never stored (NFR-14).</summary>
    public string ApiKeyHash { get; set; } = string.Empty;

    /// <summary>Webhook target; null means events are marked not applicable (BL-94).</summary>
    public string? WebhookUrl { get; set; }
}
