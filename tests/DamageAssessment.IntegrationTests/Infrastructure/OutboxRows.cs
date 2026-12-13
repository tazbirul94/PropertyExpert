using Npgsql;

namespace DamageAssessment.IntegrationTests;

/// <summary>Reads the outbox table with plain SQL; the entity is internal to Infrastructure and tests prove what is stored.</summary>
internal static class OutboxRows
{
    internal sealed record Row(Guid Id, Guid RequestId, Guid CorporationId, string Type, int Sequence, string Status, int FailedAttempts, DateTimeOffset NextAttemptAtUtc, int ClaimCount, string? LastError, Guid? LeaseToken);

    public static async Task<IReadOnlyList<Row>> ReadAsync(Guid? requestId = null)
    {
        await using var connection = new NpgsqlConnection(PostgresFixture.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT id, request_id, corporation_id, type, sequence, status, failed_attempts, next_attempt_at_utc, claim_count, last_error, lease_token FROM outbox_events " +
            "WHERE @r::uuid IS NULL OR request_id = @r ORDER BY occurred_at_utc, sequence, id", connection);
        command.Parameters.AddWithValue("r", (object?)requestId ?? DBNull.Value);
        var rows = new List<Row>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add(new Row(reader.GetGuid(0), reader.GetGuid(1), reader.GetGuid(2), reader.GetString(3), reader.GetInt32(4), reader.GetString(5), reader.GetInt32(6),
                reader.GetFieldValue<DateTimeOffset>(7), reader.GetInt32(8), reader.IsDBNull(9) ? null : reader.GetString(9), reader.IsDBNull(10) ? null : reader.GetGuid(10)));
        }

        return rows;
    }
}
