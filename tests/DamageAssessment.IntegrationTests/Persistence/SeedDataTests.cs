using System.Security.Cryptography;
using System.Text;
using DamageAssessment.Infrastructure.Corporations;
using DamageAssessment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DamageAssessment.IntegrationTests.Persistence;

[TestFixture]
public class SeedDataTests
{
    private AppDbContext db = null!;

    [SetUp]
    public void SetUp() => db = PostgresFixture.CreateDbContext();

    [TearDown]
    public async Task TearDown() => await db.DisposeAsync();

    [Test, Property("Rule", "BL-05"), Property("Rule", "BL-14")]
    public async Task SeedContainsCorporationsAAndB_WithHashedKeysAndWebhookUrls()
    {
        var corporations = await db.Corporations.OrderBy(c => c.Name).ToListAsync();

        Assert.That(corporations.Select(c => c.Name), Is.EqualTo(new[] { "A", "B" }));
        Assert.That(corporations.Select(c => c.Id), Is.EqualTo(new[] { SeededCorporations.A, SeededCorporations.B }));
        Assert.That(corporations[0].ApiKeyHash, Is.EqualTo(Sha256Hex(SeededCorporations.ApiKeyA)));
        Assert.That(corporations[1].ApiKeyHash, Is.EqualTo(Sha256Hex(SeededCorporations.ApiKeyB)));
        Assert.That(corporations.Select(c => c.ApiKeyHash).Distinct().Count(), Is.EqualTo(2), "each corporation has its own key");
        Assert.That(corporations, Has.All.Matches<CorporationEntity>(c => !string.IsNullOrEmpty(c.WebhookUrl)));
    }

    [Test, Property("Rule", "BL-10"), Property("Rule", "BL-11")]
    public async Task SeedContainsTheThreeCountries_WithCurrenciesAndDefaultThresholds()
    {
        var countries = await db.Countries.OrderBy(c => c.Code).ToListAsync();

        Assert.That(countries.Select(c => (c.Code, c.Currency, c.DefaultExpertThreshold)), Is.EqualTo(new[]
        {
            ("AU", "AUD", 12_000m),
            ("DE", "EUR", 10_000m),
            ("US", "USD", 15_000m),
        }));
    }

    [Test, Property("Rule", "BL-05"), Property("Rule", "BL-12"), Property("Rule", "BL-15")]
    public async Task BothCorporationsAreConfiguredForAllCountries_AndOnlyBOverridesDe()
    {
        var rows = await db.CorporationCountries.ToListAsync();

        Assert.That(rows.Where(r => r.CorporationId == SeededCorporations.A).Select(r => r.CountryCode), Is.EquivalentTo(new[] { "DE", "AU", "US" }));
        Assert.That(rows.Where(r => r.CorporationId == SeededCorporations.B).Select(r => r.CountryCode), Is.EquivalentTo(new[] { "DE", "AU", "US" }));
        Assert.That(rows.Where(r => r.ExpertThresholdOverride is not null).Select(r => (r.CorporationId, r.CountryCode, r.ExpertThresholdOverride)),
            Is.EqualTo(new[] { (SeededCorporations.B, "DE", (decimal?)5_000m) }));
    }

    [Test, Property("Rule", "BL-13"), Property("Rule", "BL-15")]
    public async Task AlwaysExpertDamageTypes_AreFireForA_AndFireAndStormForB()
    {
        var rows = await db.CorporationExpertDamageTypes.ToListAsync();

        Assert.That(rows.Where(r => r.CorporationId == SeededCorporations.A).Select(r => r.DamageType), Is.EquivalentTo(new[] { "Fire" }));
        Assert.That(rows.Where(r => r.CorporationId == SeededCorporations.B).Select(r => r.DamageType), Is.EquivalentTo(new[] { "Fire", "Storm" }));
    }

    [Test, Property("Rule", "BL-16"), Property("Rule", "BL-17")]
    public async Task ConfigurationChanges_AreDataOnly_NoCodeChangeNeeded()
    {
        await using var transaction = await db.Database.BeginTransactionAsync();

        await db.Database.ExecuteSqlRawAsync("UPDATE corporation_countries SET expert_threshold_override = 1 WHERE country_code = 'DE' AND corporation_id = {0}", SeededCorporations.A);
        await db.Database.ExecuteSqlRawAsync("INSERT INTO countries (code, currency, default_expert_threshold) VALUES ('CH', 'CHF', 9000)");
        await db.Database.ExecuteSqlRawAsync("INSERT INTO corporations (id, name, api_key_hash) VALUES (gen_random_uuid(), 'C', 'hash-c')");

        Assert.That(await db.Countries.CountAsync(), Is.EqualTo(4));
        Assert.That(await db.Corporations.CountAsync(), Is.EqualTo(3));
        await transaction.RollbackAsync();
        Assert.That(await db.Countries.CountAsync(), Is.EqualTo(3), "the test must not change the shared seed");
    }

    private static string Sha256Hex(string value) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
