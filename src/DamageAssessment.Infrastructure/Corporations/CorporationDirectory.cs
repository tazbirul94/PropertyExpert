using System.Security.Cryptography;
using System.Text;
using DamageAssessment.Application.Corporations;
using DamageAssessment.Domain.AssessmentRequests;
using DamageAssessment.Domain.Corporations;
using DamageAssessment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DamageAssessment.Infrastructure.Corporations;

internal sealed class CorporationDirectory(AppDbContext db) : ICorporationDirectory
{
    public async Task<Guid?> FindIdByApiKeyAsync(string apiKey, CancellationToken cancellationToken)
    {
        // Only the hash is stored (NFR-14); the lookup is an equality on a unique index, case-sensitive like the key.
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(apiKey)));
        return await db.Set<CorporationEntity>()
            .Where(c => c.ApiKeyHash == hash)
            .Select(c => (Guid?)c.Id)
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<CountryRouting?> FindCountryAsync(Guid corporationId, string countryCode, CancellationToken cancellationToken)
    {
        var country = await (
            from served in db.CorporationCountries
            join c in db.Countries on served.CountryCode equals c.Code
            where served.CorporationId == corporationId && served.CountryCode == countryCode
            select new { c.Code, c.Currency, c.DefaultExpertThreshold, served.ExpertThresholdOverride })
            .AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken);
        if (country is null)
        {
            return null;
        }

        var alwaysExpert = await db.CorporationExpertDamageTypes
            .Where(t => t.CorporationId == corporationId)
            .Select(t => t.DamageType)
            .AsNoTracking()
            .ToListAsync(cancellationToken);
        var routing = RoutingConfiguration.For(
            country.DefaultExpertThreshold, country.ExpertThresholdOverride, alwaysExpert.Select(Enum.Parse<DamageType>));
        return new CountryRouting(country.Code, country.Currency, routing);
    }
}
