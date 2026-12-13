using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using DamageAssessment.Domain.AssessmentRequests;
using Microsoft.EntityFrameworkCore;

namespace DamageAssessment.IntegrationTests;

/// <summary>Idempotent intake (BL-40..BL-45): one order id per corporation, one row, even under concurrent load.</summary>
[TestFixture]
public sealed class IntakeIdempotencyTests : IDisposable
{
    private TestApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        _factory = new TestApiFactory();
        _client = _factory.CreateClient();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown() => Dispose();

    [SetUp]
    public Task SetUp() => PostgresFixture.ResetRequestsAsync();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private static async Task<int> CountRequestsAsync()
    {
        await using var db = PostgresFixture.CreateDbContext();
        return await db.AssessmentRequests.CountAsync();
    }

    [Test, Property("Rule", "BL-40"), Property("Rule", "BL-43")]
    public async Task IdenticalResubmission_Returns200WithTheOriginal()
    {
        var first = await IntakeRequests.PostAsync(_client, SeededCorporations.ApiKeyA, IntakeRequests.Valid());
        var second = await IntakeRequests.PostAsync(_client, SeededCorporations.ApiKeyA, IntakeRequests.Valid());

        Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var original = await first.Content.ReadFromJsonAsync<JsonElement>();
        var repeated = await second.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(repeated.GetProperty("id").GetGuid(), Is.EqualTo(original.GetProperty("id").GetGuid()));
        Assert.That(repeated.GetProperty("createdAtUtc").GetString(), Is.EqualTo(original.GetProperty("createdAtUtc").GetString()));
        Assert.That(second.Headers.ETag?.Tag, Is.EqualTo("\"1\""));
        Assert.That(await CountRequestsAsync(), Is.EqualTo(1));
    }

    [Test, Property("Rule", "BL-40"), Property("Rule", "BL-87")]
    public async Task DifferentDataForTheSameOrderId_Returns409NamingTheOrderId()
    {
        await IntakeRequests.PostAsync(_client, SeededCorporations.ApiKeyA, IntakeRequests.Valid());
        var changed = IntakeRequests.Valid();
        changed["estimatedDamageAmount"] = 99m;

        var response = await IntakeRequests.PostAsync(_client, SeededCorporations.ApiKeyA, changed);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        Assert.That(response.Content.Headers.ContentType?.MediaType, Is.EqualTo("application/problem+json"));
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(problem.GetProperty("code").GetString(), Is.EqualTo("external_order_id_conflict"));
        Assert.That(problem.GetProperty("detail").GetString(), Does.Contain("ORD-2026-001"));
        Assert.That(await CountRequestsAsync(), Is.EqualTo(1));
    }

    [Test, Property("Rule", "BL-41")]
    public async Task EquivalentData_AfterNormalisation_Returns200()
    {
        var original = IntakeRequests.Valid();
        original["externalOrderId"] = "ORD-N";
        original["documents"] = IntakeRequests.Documents("Invoice", "DamagePhoto");
        await IntakeRequests.PostAsync(_client, SeededCorporations.ApiKeyA, original);

        var variants = new List<JsonObject>();
        var reordered = (JsonObject)original.DeepClone();
        reordered["documents"] = IntakeRequests.Documents("DamagePhoto", "Invoice", "Invoice");
        variants.Add(reordered);
        var padded = (JsonObject)original.DeepClone();
        padded["externalOrderId"] = "  ORD-N  ";
        variants.Add(padded);
        var noDefaults = (JsonObject)original.DeepClone();
        noDefaults.Remove("isEmergency");
        variants.Add(noDefaults);
        var amountWithZero = (JsonObject)original.DeepClone();
        amountWithZero["estimatedDamageAmount"] = JsonNode.Parse("4200.500");
        variants.Add(amountWithZero);
        var withUnknown = (JsonObject)original.DeepClone();
        withUnknown["extra"] = 1;
        variants.Add(withUnknown);

        foreach (var variant in variants)
        {
            var response = await IntakeRequests.PostAsync(_client, SeededCorporations.ApiKeyA, variant);
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), variant.ToJsonString());
        }

        Assert.That(await CountRequestsAsync(), Is.EqualTo(1));
    }

    [Test, Property("Rule", "BL-41")]
    public async Task OrderIdComparison_IsCaseSensitive_SoAnotherCaseIsAnotherRequest()
    {
        var lower = IntakeRequests.Valid();
        lower["externalOrderId"] = "ord-1";
        var upper = IntakeRequests.Valid();
        upper["externalOrderId"] = "ORD-1";

        var first = await IntakeRequests.PostAsync(_client, SeededCorporations.ApiKeyA, lower);
        var second = await IntakeRequests.PostAsync(_client, SeededCorporations.ApiKeyA, upper);

        Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.Created));
    }

    [Test, Property("Rule", "BL-42")]
    public async Task Comparison_UsesTheOriginalSubmission_EvenAfterDocumentsWereAddedAndStatusChanged()
    {
        var original = IntakeRequests.Valid();
        original["documents"] = IntakeRequests.Documents();
        var created = await (await IntakeRequests.PostAsync(_client, SeededCorporations.ApiKeyA, original)).Content.ReadFromJsonAsync<JsonElement>();
        var id = created.GetProperty("id").GetGuid();
        await using (var db = PostgresFixture.CreateDbContext())
        {
            var stored = await db.AssessmentRequests.SingleAsync(r => r.Id == id);
            stored.AddDocuments([DocumentType.DamagePhoto, DocumentType.Invoice], TestApiFactory.StartTime.AddMinutes(5));
            stored.Apply(TransitionAction.Start, TestApiFactory.StartTime.AddMinutes(6));
            await db.SaveChangesAsync();
        }

        var again = await IntakeRequests.PostAsync(_client, SeededCorporations.ApiKeyA, original);
        var asNowHeld = IntakeRequests.Valid();
        var different = await IntakeRequests.PostAsync(_client, SeededCorporations.ApiKeyA, asNowHeld);

        Assert.That(again.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var body = await again.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(body.GetProperty("status").GetString(), Is.EqualTo("InReview"), "the 200 shows the request as it is now");
        Assert.That(body.GetProperty("route").GetString(), Is.EqualTo("AutomaticReview"), "the route is not recomputed");
        Assert.That(again.Headers.ETag?.Tag, Is.EqualTo("\"3\""));
        Assert.That(different.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), "the current documents are not the original data");
    }

    [Test, Property("Rule", "BL-44"), Property("Rule", "BL-17")]
    public async Task ResubmissionThatNoLongerValidates_Returns400_NotThe200()
    {
        var body = IntakeRequests.Valid();
        body["countryCode"] = "AU";
        body["currency"] = "AUD";
        Assert.That((await IntakeRequests.PostAsync(_client, SeededCorporations.ApiKeyA, body)).StatusCode, Is.EqualTo(HttpStatusCode.Created));
        await using var db = PostgresFixture.CreateDbContext();
        await db.Database.ExecuteSqlRawAsync(
            "DELETE FROM corporation_countries WHERE corporation_id = {0} AND country_code = 'AU'", SeededCorporations.A);
        try
        {
            var response = await IntakeRequests.PostAsync(_client, SeededCorporations.ApiKeyA, body);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync(
                "INSERT INTO corporation_countries (corporation_id, country_code, expert_threshold_override) VALUES ({0}, 'AU', NULL)",
                SeededCorporations.A);
        }
    }

    [Test, Property("Rule", "BL-17")]
    public async Task ConfigurationChange_AppliesToNewRequestsOnly()
    {
        var first = IntakeRequests.Valid();
        first["externalOrderId"] = "ORD-BEFORE";
        first["estimatedDamageAmount"] = 8_000m;
        var before = await (await IntakeRequests.PostAsync(_client, SeededCorporations.ApiKeyA, first)).Content.ReadFromJsonAsync<JsonElement>();
        await using var db = PostgresFixture.CreateDbContext();
        await db.Database.ExecuteSqlRawAsync(
            "UPDATE corporation_countries SET expert_threshold_override = 7000 WHERE corporation_id = {0} AND country_code = 'DE'", SeededCorporations.A);
        try
        {
            var second = IntakeRequests.Valid();
            second["externalOrderId"] = "ORD-AFTER";
            second["estimatedDamageAmount"] = 8_000m;
            var after = await (await IntakeRequests.PostAsync(_client, SeededCorporations.ApiKeyA, second)).Content.ReadFromJsonAsync<JsonElement>();
            var reread = await (await IntakeRequests.GetAsync(_client, SeededCorporations.ApiKeyA, before.GetProperty("id").GetGuid()))
                .Content.ReadFromJsonAsync<JsonElement>();

            Assert.That(after.GetProperty("route").GetString(), Is.EqualTo("ExpertReview"), "the new threshold applies to new requests");
            Assert.That(reread.GetProperty("route").GetString(), Is.EqualTo("AutomaticReview"), "an existing request keeps its route");
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE corporation_countries SET expert_threshold_override = NULL WHERE corporation_id = {0} AND country_code = 'DE'",
                SeededCorporations.A);
        }
    }

    [Test, Property("Rule", "BL-45")]
    public async Task FiftyParallelIdenticalRequests_AcrossTwoApiInstances_CreateExactlyOneRequest()
    {
        using var secondFactory = new TestApiFactory();
        using var secondClient = secondFactory.CreateClient();
        var clients = new[] { _client, secondClient };
        using var barrier = new Barrier(50);

        var tasks = Enumerable.Range(0, 50).Select(i => Task.Run(async () =>
        {
            barrier.SignalAndWait();
            var response = await IntakeRequests.PostAsync(clients[i % 2], SeededCorporations.ApiKeyA, IntakeRequests.Valid());
            return (response.StatusCode, Body: await response.Content.ReadFromJsonAsync<JsonElement>());
        })).ToArray();
        var results = await Task.WhenAll(tasks);

        Assert.That(results.Count(r => r.StatusCode == HttpStatusCode.Created), Is.EqualTo(1));
        Assert.That(results.Count(r => r.StatusCode == HttpStatusCode.OK), Is.EqualTo(49));
        Assert.That(results.Select(r => r.Body.GetProperty("id").GetGuid()).Distinct().Count(), Is.EqualTo(1), "everybody got the same request");
        Assert.That(await CountRequestsAsync(), Is.EqualTo(1));
        await using var db = PostgresFixture.CreateDbContext();
        Assert.That(await db.AssessmentRequests.SelectMany(r => r.History).CountAsync(), Is.EqualTo(1), "one history row, no orphans from losers");
    }

    [Test, Property("Rule", "BL-45")]
    public async Task ParallelRequestsWithTheSameOrderIdButDifferentData_CreateOne_AndConflictTheRest()
    {
        using var secondFactory = new TestApiFactory();
        using var secondClient = secondFactory.CreateClient();
        var clients = new[] { _client, secondClient };
        using var barrier = new Barrier(20);

        var tasks = Enumerable.Range(0, 20).Select(i => Task.Run(async () =>
        {
            var body = IntakeRequests.Valid();
            body["estimatedDamageAmount"] = 100m + i;
            barrier.SignalAndWait();
            return (await IntakeRequests.PostAsync(clients[i % 2], SeededCorporations.ApiKeyA, body)).StatusCode;
        })).ToArray();
        var statuses = await Task.WhenAll(tasks);

        Assert.That(statuses.Count(s => s == HttpStatusCode.Created), Is.EqualTo(1));
        Assert.That(statuses.Count(s => s == HttpStatusCode.Conflict), Is.EqualTo(19));
        Assert.That(await CountRequestsAsync(), Is.EqualTo(1));
    }

    [Test, Property("Rule", "BL-04")]
    public async Task ParallelIdenticalRequests_FromTwoCorporations_CreateOneRequestEach()
    {
        using var barrier = new Barrier(20);
        var tasks = Enumerable.Range(0, 20).Select(i => Task.Run(async () =>
        {
            barrier.SignalAndWait();
            var key = i % 2 == 0 ? SeededCorporations.ApiKeyA : SeededCorporations.ApiKeyB;
            return (Key: key, (await IntakeRequests.PostAsync(_client, key, IntakeRequests.Valid())).StatusCode);
        })).ToArray();
        var results = await Task.WhenAll(tasks);

        Assert.That(results.Count(r => r.StatusCode == HttpStatusCode.Created), Is.EqualTo(2));
        Assert.That(await CountRequestsAsync(), Is.EqualTo(2));
    }
}
