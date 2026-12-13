using DamageAssessment.Infrastructure.Persistence;
using Npgsql;

namespace DamageAssessment.IntegrationTests.Persistence;

/// <summary>The advisory lock around <c>MigrateAsync</c> is always released and really serialises instances (NFR-03, NFR-18).</summary>
[TestFixture]
public sealed class MigrationLockTests
{
    private static async Task<NpgsqlConnection> OpenAsync(string connectionString)
    {
        var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        return connection;
    }

    private static async Task<bool> TryLockAsync(NpgsqlConnection connection)
    {
        await using var command = new NpgsqlCommand("SELECT pg_try_advisory_lock(@key)", connection);
        command.Parameters.AddWithValue("key", DatabaseMigration.MigrationLockKey);
        return (bool)(await command.ExecuteScalarAsync())!;
    }

    private static async Task ExecuteAsync(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    [Test, Property("Rule", "NFR-03"), Property("Rule", "NFR-18")]
    public async Task AfterASuccessfulMigration_TheLockIsFree_EvenAfterManyRunsThatReusePooledConnections()
    {
        var connectionString = await PostgresFixture.CreateEmptyDatabaseAsync($"lock_ok_{Guid.NewGuid():N}");

        for (var run = 0; run < 5; run++)
        {
            await using var db = PostgresFixture.CreateDbContext(connectionString);
            await db.MigrateWithLockAsync();
        }

        await using var probe = await OpenAsync(connectionString);
        Assert.That(await TryLockAsync(probe), Is.True, "a pooled connection must not keep the lock");
    }

    [Test, Property("Rule", "NFR-03"), Property("Rule", "NFR-18")]
    public async Task WhenTheMigrationFails_TheOriginalErrorSurfaces_AndTheLockIsFree()
    {
        var connectionString = await PostgresFixture.CreateEmptyDatabaseAsync($"lock_fail_{Guid.NewGuid():N}");
        await using (var setup = await OpenAsync(connectionString))
        {
            // A foreign table with the name of the first migration's table makes InitialCreate fail (42P07).
            await ExecuteAsync(setup, "CREATE TABLE corporations (id int)");
        }

        await using var db = PostgresFixture.CreateDbContext(connectionString);
        var failure = Assert.ThrowsAsync<PostgresException>(() => db.MigrateWithLockAsync());

        Assert.That(failure!.SqlState, Is.EqualTo(PostgresErrorCodes.DuplicateTable));
        await using var probe = await OpenAsync(connectionString);
        Assert.That(await TryLockAsync(probe), Is.True);
    }

    [Test, Property("Rule", "NFR-03"), Property("Rule", "NFR-18")]
    public async Task AWaitingInstance_BlocksWhileTheLockIsHeld_AndMigratesAfterItIsReleased()
    {
        var connectionString = await PostgresFixture.CreateEmptyDatabaseAsync($"lock_wait_{Guid.NewGuid():N}");
        await using var holder = await OpenAsync(connectionString);
        Assert.That(await TryLockAsync(holder), Is.True);

        await using var db = PostgresFixture.CreateDbContext(connectionString);
        var migration = db.MigrateWithLockAsync();
        await WaitUntilAnAdvisoryLockIsWaitedForAsync(connectionString);

        Assert.That(migration.IsCompleted, Is.False, "the waiter must not migrate while another instance holds the lock");
        await ExecuteAsync(holder, $"SELECT pg_advisory_unlock({DatabaseMigration.MigrationLockKey})");
        await migration;
        await using var verify = PostgresFixture.CreateDbContext(connectionString);
        Assert.That(await Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions
            .GetPendingMigrationsAsync(verify.Database), Is.Empty);
    }

    // Polls the server (not a fixed sleep) until a session is waiting for an advisory lock.
    private static async Task WaitUntilAnAdvisoryLockIsWaitedForAsync(string connectionString)
    {
        await using var probe = await OpenAsync(connectionString);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        while (true)
        {
            await using var command = new NpgsqlCommand("SELECT count(*) FROM pg_locks WHERE locktype = 'advisory' AND NOT granted", probe);
            if ((long)(await command.ExecuteScalarAsync(timeout.Token))! > 0)
            {
                return;
            }

            await Task.Delay(20, timeout.Token);
        }
    }
}
