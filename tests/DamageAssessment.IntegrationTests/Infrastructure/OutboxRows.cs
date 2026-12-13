using Npgsql;

namespace DamageAssessment.IntegrationTests;

/// <summary>Reads the outbox table with plain SQL; the entity is internal to Infrastructure and tests prove what is stored.</summary>
internal static class OutboxRows
{
    internal sealed record Row(Guid Id, Guid RequestId, Guid CorporationId, string Type, int Sequence, string Status, int FailedAttempts);

    public static async Task<IReadOnlyList<Row>> ReadAsync(Guid? requestId = null)
    {
        await using var connection = new NpgsqlConnection(PostgresFixture.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT id, request_id, corporation_id, type, sequence, status, failed_attempts FROM outbox_events " +
            "WHERE @r::uuid IS NULL OR request_id = @r ORDER BY sequence", connection);
        command.Parameters.AddWithValue("r", (object?)requestId ?? DBNull.Value);
        var rows = new List<Row>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add(new Row(reader.GetGuid(0), reader.GetGuid(1), reader.GetGuid(2), reader.GetString(3), reader.GetInt32(4), reader.GetString(5), reader.GetInt32(6)));
        }

        return rows;
    }
}
