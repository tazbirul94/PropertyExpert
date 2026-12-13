using Npgsql;

namespace DamageAssessment.IntegrationTests;

/// <summary>Points the seeded corporations at a test receiver and puts the seed URLs back afterwards (configuration is never left changed).</summary>
internal static class WebhookTargets
{
    public static Task SetAsync(Guid corporationId, string? url) => ExecuteAsync(corporationId, url);

    public static async Task RestoreSeedAsync()
    {
        await ExecuteAsync(SeededCorporations.A, "http://webhook-receiver:8080/hooks/corporation-a");
        await ExecuteAsync(SeededCorporations.B, "http://webhook-receiver:8080/hooks/corporation-b");
    }

    private static async Task ExecuteAsync(Guid corporationId, string? url)
    {
        await using var connection = new NpgsqlConnection(PostgresFixture.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("UPDATE corporations SET webhook_url = @url WHERE id = @id", connection);
        command.Parameters.AddWithValue("url", (object?)url ?? DBNull.Value);
        command.Parameters.AddWithValue("id", corporationId);
        await command.ExecuteNonQueryAsync();
    }
}
