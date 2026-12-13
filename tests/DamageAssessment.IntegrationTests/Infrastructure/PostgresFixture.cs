using DamageAssessment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Testcontainers.PostgreSql;

namespace DamageAssessment.IntegrationTests;

/// <summary>
/// One real PostgreSQL container for the whole test run (docs/Plan.md testing strategy). Docker must be running.
/// The main database is migrated once; tests reset only request data, never configuration.
/// </summary>
[SetUpFixture]
public sealed class PostgresFixture
{
    private static PostgreSqlContainer? container;

    /// <summary>Connection string of the migrated main database.</summary>
    public static string ConnectionString { get; private set; } = string.Empty;

    [OneTimeSetUp]
    public static async Task StartAsync()
    {
        container = new PostgreSqlBuilder("postgres:17-alpine").Build();
        await container.StartAsync();
        ConnectionString = container.GetConnectionString();

        await using var db = CreateDbContext();
        await db.Database.MigrateAsync();
    }

    [OneTimeTearDown]
    public static async Task StopAsync()
    {
        if (container is not null)
        {
            await container.DisposeAsync();
        }
    }

    public static AppDbContext CreateDbContext(string? connectionString = null) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connectionString ?? ConnectionString).Options);

    /// <summary>Creates an empty database in the same container and returns its connection string.</summary>
    public static async Task<string> CreateEmptyDatabaseAsync(string name)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"CREATE DATABASE \"{name}\"", connection);
        await command.ExecuteNonQueryAsync();
        return new NpgsqlConnectionStringBuilder(ConnectionString) { Database = name }.ConnectionString;
    }

    /// <summary>Deletes request data (history and outbox events included). Configuration and seed tables are never touched.</summary>
    public static async Task<int> CountRequestsAsync()
    {
        await using var db = CreateDbContext();
        return await db.AssessmentRequests.CountAsync();
    }

    public static async Task ResetRequestsAsync()
    {
        await using var db = CreateDbContext();
        await db.Database.ExecuteSqlRawAsync("TRUNCATE TABLE assessment_requests, outbox_events CASCADE");
    }
}
