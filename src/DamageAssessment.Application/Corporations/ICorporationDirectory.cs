namespace DamageAssessment.Application.Corporations;

/// <summary>Port to the tenant data (BL-01, BL-16). Read on every intake: no cache, so a change applies to new requests at once (BL-17).</summary>
public interface ICorporationDirectory
{
    /// <summary>The corporation that owns this API key, or null when the key is unknown.</summary>
    Task<Guid?> FindIdByApiKeyAsync(string apiKey, CancellationToken cancellationToken);

    /// <summary>The country as configured for this corporation, or null when the corporation does not serve it (BL-10..BL-13).</summary>
    Task<CountryRouting?> FindCountryAsync(Guid corporationId, string countryCode, CancellationToken cancellationToken);
}
