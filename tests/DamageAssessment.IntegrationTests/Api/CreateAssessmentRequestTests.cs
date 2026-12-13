using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using DamageAssessment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DamageAssessment.IntegrationTests;

/// <summary>The create endpoint: response shape, validation, error format, limits, tenant isolation (BL-03, BL-04, BL-20..BL-27, BL-86).</summary>
[TestFixture]
public sealed class CreateAssessmentRequestTests : IDisposable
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

    private async Task<(HttpStatusCode Status, JsonElement Body)> PostAsync(string apiKey, JsonObject body)
    {
        var response = await IntakeRequests.PostAsync(_client, apiKey, body);
        return (response.StatusCode, await response.Content.ReadFromJsonAsync<JsonElement>());
    }

    private static string[] ErrorFields(JsonElement problem) => [.. problem.GetProperty("errors").EnumerateArray().Select(e => e.GetProperty("field").GetString()!)];

    [Test, Property("Rule", "BL-86"), Property("Rule", "BL-72")]
    public async Task Created_ReturnsTheDocumentedBody_WithLocationAndETag()
    {
        var response = await IntakeRequests.PostAsync(_client, SeededCorporations.ApiKeyA, IntakeRequests.Valid());

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var id = body.GetProperty("id").GetGuid();
        Assert.That(response.Headers.Location?.ToString(), Does.EndWith($"/api/assessment-requests/{id}"));
        Assert.That(response.Headers.ETag?.Tag, Is.EqualTo("\"1\""));
        Assert.That(body.GetProperty("externalOrderId").GetString(), Is.EqualTo("ORD-2026-001"));
        Assert.That(body.GetProperty("status").GetString(), Is.EqualTo("Open"));
        Assert.That(body.GetProperty("route").GetString(), Is.EqualTo("AutomaticReview"));
        Assert.That(body.GetProperty("routingReason").GetString(), Is.EqualTo("RequiredDocumentsPresent"));
        Assert.That(body.GetProperty("missingDocuments").GetArrayLength(), Is.Zero);
        Assert.That(body.GetProperty("documents").EnumerateArray().Select(d => d.GetString()), Is.EqualTo(new[] { "DamagePhoto", "Invoice" }));
        Assert.That(body.GetProperty("createdAtUtc").GetString(), Is.EqualTo("2026-12-01T12:00:00Z"));
        Assert.That(body.GetProperty("updatedAtUtc").GetString(), Is.EqualTo("2026-12-01T12:00:00Z"));
    }

    [Test, Property("Rule", "BL-41")]
    public async Task MissingOptionalFields_TakeTheirDefaults()
    {
        var body = IntakeRequests.Valid();
        body.Remove("isEmergency");
        body.Remove("documents");

        var (status, created) = await PostAsync(SeededCorporations.ApiKeyA, body);

        Assert.That(status, Is.EqualTo(HttpStatusCode.Created));
        Assert.That(created.GetProperty("documents").GetArrayLength(), Is.Zero);
        Assert.That(created.GetProperty("route").GetString(), Is.EqualTo("ManualReview"));
    }

    [Test, Property("Rule", "BL-22")]
    public async Task UnknownFields_AreIgnored_AndNeverStored()
    {
        var body = IntakeRequests.Valid();
        body["status"] = "Completed";
        body["id"] = Guid.Empty.ToString();

        var (status, created) = await PostAsync(SeededCorporations.ApiKeyA, body);

        Assert.That(status, Is.EqualTo(HttpStatusCode.Created));
        Assert.That(created.GetProperty("status").GetString(), Is.EqualTo("Open"));
        Assert.That(created.GetProperty("id").GetGuid(), Is.Not.EqualTo(Guid.Empty));
    }

    [Test, Property("Rule", "BL-20"), Property("Rule", "BL-87")]
    public async Task SeveralFailingFields_ReturnOneProblemListingThemAll()
    {
        var body = IntakeRequests.Valid();
        body["externalOrderId"] = "  ";
        body["estimatedDamageAmount"] = "lots";
        body["damageType"] = "water";
        body["incidentDate"] = "2099-01-01";
        body["documents"] = IntakeRequests.Documents("Invoice", "Bogus");
        var response = await IntakeRequests.PostAsync(_client, SeededCorporations.ApiKeyA, body);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(response.Content.Headers.ContentType?.MediaType, Is.EqualTo("application/problem+json"));
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(problem.GetProperty("code").GetString(), Is.EqualTo("validation_failed"));
        Assert.That(
            ErrorFields(problem),
            Is.EquivalentTo(new[] { "externalOrderId", "estimatedDamageAmount", "damageType", "incidentDate", "documents[1]" }));
        Assert.That(problem.GetProperty("errors").EnumerateArray().All(e => e.GetProperty("message").GetString()!.Length > 0), Is.True);
        Assert.That(await CountRequestsAsync(), Is.Zero, "nothing is stored when validation fails");
    }

    [TestCase("{ not json")]
    [TestCase("")]
    [TestCase("[]")]
    [TestCase("\"text\"")]
    [TestCase("42")]
    [TestCase("null")]
    [Property("Rule", "BL-21")]
    public async Task MalformedOrNonObjectBody_Returns400InvalidJson(string raw)
    {
        var response = await IntakeRequests.PostRawAsync(_client, SeededCorporations.ApiKeyA, raw);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(response.Content.Headers.ContentType?.MediaType, Is.EqualTo("application/problem+json"));
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(problem.GetProperty("code").GetString(), Is.EqualTo("invalid_json"));
    }

    [TestCase("estimatedDamageAmount", "4200.50")]
    [TestCase("isEmergency", "\"yes\"")]
    [TestCase("documents", "\"Invoice\"")]
    [Property("Rule", "BL-21")]
    public async Task WrongValueType_Returns400WithTheSameFormatAsRuleFailures(string field, string rawValue)
    {
        var body = IntakeRequests.Valid();
        body[field] = field == "estimatedDamageAmount" ? "4200.50" : JsonNode.Parse(rawValue);

        var response = await IntakeRequests.PostAsync(_client, SeededCorporations.ApiKeyA, body);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(problem.GetProperty("code").GetString(), Is.EqualTo("validation_failed"));
        Assert.That(ErrorFields(problem), Is.EqualTo(new[] { field }));
    }

    [Test, Property("Rule", "BL-10")]
    public async Task CountryNotConfiguredForTheCorporation_IsAFieldError()
    {
        var body = IntakeRequests.Valid();
        body["countryCode"] = "FR";
        body["currency"] = "EUR";

        var (status, problem) = await PostAsync(SeededCorporations.ApiKeyA, body);

        Assert.That(status, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(ErrorFields(problem), Is.EqualTo(new[] { "countryCode" }), "one root cause, one error (BL-24)");
    }

    [Test, Property("Rule", "BL-10")]
    public async Task CurrencyOfAnotherCountry_IsAFieldError()
    {
        var body = IntakeRequests.Valid();
        body["currency"] = "USD";

        var (status, problem) = await PostAsync(SeededCorporations.ApiKeyA, body);

        Assert.That(status, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(ErrorFields(problem), Is.EqualTo(new[] { "currency" }));
    }

    [TestCase("2026-12-01", HttpStatusCode.Created)]
    [TestCase("2023-12-01", HttpStatusCode.Created)]
    [TestCase("2023-11-30", HttpStatusCode.BadRequest)]
    [TestCase("2026-12-02", HttpStatusCode.BadRequest)]
    [Property("Rule", "BL-23")]
    public async Task IncidentDate_LimitsAreEvaluatedAgainstTheInjectedUtcClock(string date, HttpStatusCode expected)
    {
        var body = IntakeRequests.Valid();
        body["incidentDate"] = date;

        var (status, _) = await PostAsync(SeededCorporations.ApiKeyA, body);

        Assert.That(status, Is.EqualTo(expected));
    }

    [Test, Property("Rule", "BL-23")]
    public async Task IncidentDate_FollowsTheClock_NotTheSystemDate()
    {
        // Its own host: a fake clock only moves forward, so it must not be shared with the other tests.
        using var factory = new TestApiFactory();
        factory.Clock.SetUtcNow(new DateTimeOffset(2030, 6, 15, 8, 0, 0, TimeSpan.Zero));
        using var client = factory.CreateClient();
        var tooOld = IntakeRequests.Valid();
        var today = IntakeRequests.Valid();
        today["externalOrderId"] = "ORD-TODAY";
        today["incidentDate"] = "2030-06-15";

        var oldResponse = await IntakeRequests.PostAsync(client, SeededCorporations.ApiKeyA, tooOld);
        var todayResponse = await IntakeRequests.PostAsync(client, SeededCorporations.ApiKeyA, today);

        Assert.That(oldResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), "2026-11-18 is more than 3 years before the fake date");
        Assert.That(todayResponse.StatusCode, Is.EqualTo(HttpStatusCode.Created));
    }

    [TestCase("4200.5")]
    [TestCase("4200.50")]
    [TestCase("4200.500")]
    [TestCase("0.01")]
    [TestCase("9999999999999999.99")]
    [Property("Rule", "BL-25")]
    public async Task Amount_AcceptsTrailingZerosAndTheLimits(string rawAmount)
    {
        var response = await IntakeRequests.PostRawAsync(_client, SeededCorporations.ApiKeyA, AmountBody(rawAmount));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), await response.Content.ReadAsStringAsync());
    }

    [TestCase("4200.505")]
    [TestCase("0.009")]
    [TestCase("0")]
    [TestCase("-3")]
    [TestCase("10000000000000000")]
    [TestCase("1e400")]
    [Property("Rule", "BL-25")]
    public async Task Amount_OutsideTheLimits_IsAFieldError_NeverA500(string rawAmount)
    {
        var response = await IntakeRequests.PostRawAsync(_client, SeededCorporations.ApiKeyA, AmountBody(rawAmount));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(ErrorFields(problem), Is.EqualTo(new[] { "estimatedDamageAmount" }));
    }

    private static string AmountBody(string rawAmount) =>
        IntakeRequests.Valid().ToJsonString().Replace("4200.50", rawAmount, StringComparison.Ordinal);

    [TestCase("application/x-www-form-urlencoded")]
    [TestCase("text/plain")]
    [Property("Rule", "BL-21")]
    public async Task BodyIsReadAsJson_WhateverContentTypeTheCallerSent(string contentType)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, IntakeRequests.Path)
        {
            Content = new StringContent(IntakeRequests.Valid().ToJsonString(), System.Text.Encoding.UTF8, contentType),
        };
        request.Headers.Add("X-Api-Key", SeededCorporations.ApiKeyA);

        var response = await _client.SendAsync(request);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), await response.Content.ReadAsStringAsync());
    }

    [TestCase("A\\u0000B")]
    [TestCase("A\\u0007B")]
    [TestCase("A\\ud800B")]
    [TestCase("A\\udc00")]
    [Property("Rule", "BL-20")]
    public async Task TextThatTheDatabaseCannotStore_IsAFieldError_NeverA500(string escapedValue)
    {
        var raw = IntakeRequests.Valid().ToJsonString().Replace("ORD-2026-001", escapedValue, StringComparison.Ordinal);

        var response = await IntakeRequests.PostRawAsync(_client, SeededCorporations.ApiKeyA, raw);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), await response.Content.ReadAsStringAsync());
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(ErrorFields(problem), Is.EqualTo(new[] { "externalOrderId" }));
    }

    [Test, Property("Rule", "BL-87")]
    public async Task BodyOver64KiB_Returns413PayloadTooLarge()
    {
        var body = IntakeRequests.Valid();
        body["padding"] = new string('x', 70 * 1024);

        var response = await IntakeRequests.PostAsync(_client, SeededCorporations.ApiKeyA, body);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.RequestEntityTooLarge));
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(problem.GetProperty("code").GetString(), Is.EqualTo("payload_too_large"));
        Assert.That(await CountRequestsAsync(), Is.Zero);
    }

    [Test, Property("Rule", "BL-02"), Property("Rule", "BL-86")]
    public async Task WithoutKey_Is401_EvenForAnInvalidBody()
    {
        var response = await IntakeRequests.PostRawAsync(_client, null, "{ not json");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test, Property("Rule", "BL-04")]
    public async Task SameExternalOrderId_IsAllowedForTwoCorporations_WithSeparateRequests()
    {
        var (statusA, createdA) = await PostAsync(SeededCorporations.ApiKeyA, IntakeRequests.Valid());
        var (statusB, createdB) = await PostAsync(SeededCorporations.ApiKeyB, IntakeRequests.Valid());

        Assert.That(statusA, Is.EqualTo(HttpStatusCode.Created));
        Assert.That(statusB, Is.EqualTo(HttpStatusCode.Created));
        Assert.That(createdA.GetProperty("id").GetGuid(), Is.Not.EqualTo(createdB.GetProperty("id").GetGuid()));
        Assert.That(await CountRequestsAsync(), Is.EqualTo(2));
    }

    [Test, Property("Rule", "BL-91"), Property("Rule", "BL-75")]
    public async Task Creation_StoresTheRequestAndItsFirstHistoryEntryTogether()
    {
        var (_, created) = await PostAsync(SeededCorporations.ApiKeyA, IntakeRequests.Valid());

        await using var db = PostgresFixture.CreateDbContext();
        var stored = await db.AssessmentRequests.Include(r => r.History).SingleAsync(r => r.Id == created.GetProperty("id").GetGuid());
        Assert.That(stored.CorporationId, Is.EqualTo(SeededCorporations.A));
        Assert.That(stored.History, Has.Count.EqualTo(1));
        Assert.That(stored.History[0].Version, Is.EqualTo(1));
        Assert.That(stored.History[0].Trigger.ToString(), Is.EqualTo("Created"));
    }

    private static async Task<int> CountRequestsAsync()
    {
        await using var db = PostgresFixture.CreateDbContext();
        return await db.AssessmentRequests.CountAsync();
    }
}
