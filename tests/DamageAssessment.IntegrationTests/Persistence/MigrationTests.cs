using DamageAssessment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DamageAssessment.IntegrationTests.Persistence;

[TestFixture]
public class MigrationTests
{
    private const int ParallelInstances = 8;

    [Test, Property("Rule", "NFR-03"), Property("Rule", "NFR-18")]
    public async Task ConcurrentMigrations_OnAnEmptyDatabase_AllSucceed_AndApplyEverythingExactlyOnce([Values(1, 2, 3)] int round)
    {
        var connectionString = await PostgresFixture.CreateEmptyDatabaseAsync($"migration_race_{round}_{Guid.NewGuid():N}");
        using var start = new ManualResetEventSlim(false);

        var instances = Enumerable.Range(0, ParallelInstances).Select(_ => Task.Run(async () =>
        {
            await using var db = PostgresFixture.CreateDbContext(connectionString);
            start.Wait();
            await db.Database.MigrateAsync();
        })).ToArray();
        start.Set();
        await Task.WhenAll(instances);

        await using var verify = PostgresFixture.CreateDbContext(connectionString);
        var expectedMigrations = verify.Database.GetMigrations().Count();
        Assert.That((await verify.Database.GetAppliedMigrationsAsync()).Count(), Is.EqualTo(expectedMigrations), "one history row per migration");
        Assert.That(await verify.Database.GetPendingMigrationsAsync(), Is.Empty);
        Assert.That(await verify.Corporations.CountAsync(), Is.EqualTo(2), "seed applied exactly once");
        Assert.That(await verify.Countries.CountAsync(), Is.EqualTo(3));
        Assert.That(await verify.CorporationCountries.CountAsync(), Is.EqualTo(6));
        Assert.That(await verify.CorporationExpertDamageTypes.CountAsync(), Is.EqualTo(3));
    }

    [Test, Property("Rule", "NFR-03")]
    public async Task MigratingAnAlreadyMigratedDatabase_IsANoOp()
    {
        await using var db = PostgresFixture.CreateDbContext();

        await db.Database.MigrateAsync();
        await db.Database.MigrateAsync();

        Assert.That(await db.Corporations.CountAsync(), Is.EqualTo(2));
    }
}
