using System.Security.Claims;

namespace DamageAssessment.Api.Common;

public static class ClaimsPrincipalExtensions
{
    /// <summary>The corporation resolved from the API key (BL-01). Only valid on authenticated requests.</summary>
    public static Guid GetCorporationId(this ClaimsPrincipal user) =>
        Guid.Parse(user.FindFirstValue(ApiKeyDefaults.CorporationIdClaim)
            ?? throw new InvalidOperationException("No corporation claim on an authenticated request."));
}
