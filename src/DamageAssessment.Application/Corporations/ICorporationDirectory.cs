namespace DamageAssessment.Application.Corporations;

/// <summary>Port to the tenant data (BL-01, BL-16). Routing configuration is added in Phase 4.</summary>
public interface ICorporationDirectory
{
    /// <summary>The corporation that owns this API key, or null when the key is unknown.</summary>
    Task<Guid?> FindIdByApiKeyAsync(string apiKey, CancellationToken cancellationToken);
}
