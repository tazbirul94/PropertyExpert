using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace DamageAssessment.Infrastructure.Persistence;

public static class DatabaseMigration
{
    /// <summary>Arbitrary constant shared by every instance of this service; only has to be the same everywhere.</summary>
    public const long MigrationLockKey = 0x4441_4D41_4745_0001;

    // How long an instance waits for another instance's migration before it gives up and fails its start (the orchestrator
    // restarts it). The default command timeout of 30 s is too short for a slow migration.
    private static readonly TimeSpan MaxLockWait = TimeSpan.FromMinutes(5);

    /// <summary>Applies pending migrations at startup (Plan decision 11), safe when several instances start at once.</summary>
    public static async Task MigrateDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.MigrateWithLockAsync(cancellationToken);
    }

    /// <summary>
    /// Runs <c>MigrateAsync</c> while holding a PostgreSQL advisory lock. EF's own lock is not enough once more than one
    /// migration exists: an instance reads the applied migrations before it waits for that lock and then re-applies a
    /// migration the winner has just finished ("relation already exists", found in Phase 5). Inside our lock the list is read
    /// after the previous holder has finished. Never call this inside an explicit transaction: EF then skips its own lock.
    /// </summary>
    /// <remarks>
    /// Session management: the lock is session-level, so it lives on its own <b>non-pooled</b> connection. Closing that
    /// connection ends the session and PostgreSQL releases the lock, whatever happens (an exception, a failed unlock, a killed
    /// process). A pooled connection would stay open with the lock still held. The migration itself uses the context's normal
    /// pooled connection, so a waiting instance never holds more than one extra connection.
    /// </remarks>
    public static async Task MigrateWithLockAsync(this AppDbContext db, CancellationToken cancellationToken = default)
    {
        var connectionString = new NpgsqlConnectionStringBuilder(db.Database.GetConnectionString())
        {
            Pooling = false,
            CommandTimeout = (int)MaxLockWait.TotalSeconds,
        }.ConnectionString;

        await using var lockConnection = new NpgsqlConnection(connectionString);
        await lockConnection.OpenAsync(cancellationToken);
        await using (var acquire = new NpgsqlCommand("SELECT pg_advisory_lock(@key)", lockConnection))
        {
            acquire.Parameters.AddWithValue("key", MigrationLockKey);
            await acquire.ExecuteNonQueryAsync(cancellationToken);
        }

        try
        {
            await db.Database.MigrateAsync(cancellationToken);
        }
        finally
        {
            await ReleaseAsync(lockConnection);
        }
    }

    // Best effort and early: the lock is also released when the connection closes, so a failure here must never replace the
    // migration's own exception.
    private static async Task ReleaseAsync(NpgsqlConnection lockConnection)
    {
        try
        {
            await using var release = new NpgsqlCommand("SELECT pg_advisory_unlock(@key)", lockConnection);
            release.Parameters.AddWithValue("key", MigrationLockKey);
            await release.ExecuteNonQueryAsync(CancellationToken.None);
        }
        catch (NpgsqlException)
        {
            // The session is broken or gone, which already released the lock.
        }
    }
}
