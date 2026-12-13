using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Npgsql;

namespace DamageAssessment.IntegrationTests;

/// <summary>GET /api/assessment-requests/{id}/history (BL-75..BL-79, T-13).</summary>
[TestFixture]
public sealed class HistoryEndpointTests : ApiTestFixtureBase
{
    private static async Task<JsonElement[]> ItemsAsync(HttpResponseMessage response) =>
        [.. (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("items").EnumerateArray()];

    [Test, Property("Rule", "BL-75"), Property("Rule", "BL-76"), Property("Rule", "BL-77"), Property("Rule", "BL-78")]
    public async Task History_ListsEveryChangeOldestFirst_WithTriggersAndBeforeAfterValues()
    {
        var (id, etag) = await LifecycleRequests.CreateAwaitingAsync(Client);
        etag = (await LifecycleRequests.AddDocumentsAsync(Client, SeededCorporations.ApiKeyA, id, etag, "DamagePhoto")).Headers.ETag!.Tag;
        etag = (await LifecycleRequests.AddDocumentsAsync(Client, SeededCorporations.ApiKeyA, id, etag, "Invoice")).Headers.ETag!.Tag;
        etag = (await LifecycleRequests.TransitionAsync(Client, SeededCorporations.ApiKeyA, id, etag, "Start")).Headers.ETag!.Tag;
        await LifecycleRequests.TransitionAsync(Client, SeededCorporations.ApiKeyA, id, etag, "Cancel");

        var response = await LifecycleRequests.HistoryAsync(Client, SeededCorporations.ApiKeyA, id);
        var items = await ItemsAsync(response);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(items.Select(i => i.GetProperty("version").GetInt32()), Is.EqualTo(new[] { 1, 2, 3, 4, 5 }));
        Assert.That(items.Select(i => i.GetProperty("trigger").GetString()),
            Is.EqualTo(new[] { "Created", "DocumentsAdded", "DocumentsAdded", "Started", "Cancelled" }));
        Assert.That(items[0].GetProperty("statusBefore").ValueKind, Is.EqualTo(JsonValueKind.Null), "creation has no before values (BL-75)");
        Assert.That(items[0].GetProperty("routeBefore").ValueKind, Is.EqualTo(JsonValueKind.Null));
        Assert.That(items[0].GetProperty("statusAfter").GetString(), Is.EqualTo("AwaitingDocuments"));
        Assert.That(items[1].GetProperty("statusBefore").GetString(), Is.EqualTo("AwaitingDocuments"));
        Assert.That(items[1].GetProperty("statusAfter").GetString(), Is.EqualTo("AwaitingDocuments"));
        Assert.That(items[2].GetProperty("statusAfter").GetString(), Is.EqualTo("Open"));
        Assert.That(items[2].GetProperty("routeBefore").GetString(), Is.EqualTo("ManualReview"));
        Assert.That(items[2].GetProperty("routeAfter").GetString(), Is.EqualTo("AutomaticReview"));
        Assert.That(items[4].GetProperty("statusBefore").GetString(), Is.EqualTo("InReview"));
        Assert.That(items[4].GetProperty("statusAfter").GetString(), Is.EqualTo("Cancelled"));
        Assert.That(items[1].TryGetProperty("occurredAtUtc", out _), Is.True);
    }

    [Test, Property("Rule", "BL-79"), Property("Rule", "BL-78")]
    public async Task History_IsOrderedByVersion_EvenWhenAllTimestampsAreEqual()
    {
        // The test clock never advances, so every entry carries the same time: only the version can order them.
        var (id, etag) = await LifecycleRequests.CreateOpenAsync(Client);
        etag = (await LifecycleRequests.AddDocumentsAsync(Client, SeededCorporations.ApiKeyA, id, etag, "Invoice")).Headers.ETag!.Tag;
        etag = (await LifecycleRequests.TransitionAsync(Client, SeededCorporations.ApiKeyA, id, etag, "Start")).Headers.ETag!.Tag;
        await LifecycleRequests.TransitionAsync(Client, SeededCorporations.ApiKeyA, id, etag, "Complete");

        var items = await ItemsAsync(await LifecycleRequests.HistoryAsync(Client, SeededCorporations.ApiKeyA, id));

        Assert.That(items.Select(i => i.GetProperty("occurredAtUtc").GetString()).Distinct().Count(), Is.EqualTo(1));
        Assert.That(items.Select(i => i.GetProperty("version").GetInt32()), Is.EqualTo(new[] { 1, 2, 3, 4 }));
    }

    [Test, Property("Rule", "BL-79"), Property("Rule", "BL-76")]
    public async Task History_IsOrderedByVersion_NotByStorageOrOrTime()
    {
        // Rewind the earliest entry's time into the future directly in the table (as a sibling process with a skewed clock
        // would write it) after dropping the immutability trigger for this one statement: only the version may order.
        var (id, etag) = await LifecycleRequests.CreateOpenAsync(Client);
        await LifecycleRequests.TransitionAsync(Client, SeededCorporations.ApiKeyA, id, etag, "Start");
        await using (var connection = new NpgsqlConnection(PostgresFixture.ConnectionString))
        {
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand(
                "ALTER TABLE assessment_request_history DISABLE TRIGGER USER; " +
                "UPDATE assessment_request_history SET occurred_at_utc = occurred_at_utc + interval '1 day' WHERE version = 1; " +
                "ALTER TABLE assessment_request_history ENABLE TRIGGER USER;", connection);
            await command.ExecuteNonQueryAsync();
        }

        var items = await ItemsAsync(await LifecycleRequests.HistoryAsync(Client, SeededCorporations.ApiKeyA, id));

        Assert.That(items.Select(i => i.GetProperty("version").GetInt32()), Is.EqualTo(new[] { 1, 2 }));
    }

    [Test, Property("Rule", "BL-03")]
    public async Task History_OfAnotherCorporationsOrUnknownRequest_Returns404()
    {
        var (id, _) = await LifecycleRequests.CreateOpenAsync(Client);

        var foreign = await LifecycleRequests.HistoryAsync(Client, SeededCorporations.ApiKeyB, id);
        var unknown = await LifecycleRequests.HistoryAsync(Client, SeededCorporations.ApiKeyA, Guid.NewGuid());

        Assert.That(foreign.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That(unknown.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test, Property("Rule", "BL-06")]
    public async Task History_WithoutApiKey_Returns401()
    {
        var response = await LifecycleRequests.HistoryAsync(Client, null, Guid.NewGuid());

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }
}
