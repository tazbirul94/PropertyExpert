using System.Security.Cryptography;
using System.Text;
using DamageAssessment.Application.Corporations;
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
}
