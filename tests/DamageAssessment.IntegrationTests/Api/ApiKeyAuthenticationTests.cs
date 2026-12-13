using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace DamageAssessment.IntegrationTests;

[TestFixture]
public sealed class ApiKeyAuthenticationTests : IDisposable
{
    private TestApiFactory _factory = null!;
    private HttpClient _client = null!;

    [SetUp]
    public void SetUp()
    {
        _factory = new TestApiFactory();
        _client = _factory.CreateClient();
    }

    [TearDown]
    public void TearDown() => Dispose();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private static HttpRequestMessage WhoAmI(string? apiKey)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/test/whoami");
        if (apiKey is not null)
        {
            request.Headers.TryAddWithoutValidation("X-Api-Key", apiKey);
        }

        return request;
    }

    [Test, Property("Rule", "BL-02")]
    public async Task MissingKey_Returns401WithProblemDetailsAndCode()
    {
        var response = await _client.SendAsync(WhoAmI(null));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That(response.Content.Headers.ContentType?.MediaType, Is.EqualTo("application/problem+json"));
        Assert.That(response.Headers.WwwAuthenticate, Is.Not.Empty);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(body.GetProperty("code").GetString(), Is.EqualTo("unauthorized"));
        Assert.That(body.GetProperty("status").GetInt32(), Is.EqualTo(401));
        Assert.That(body.GetProperty("traceId").GetString(), Is.Not.Empty);
    }

    [TestCase("not-a-real-key")]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase("DEV-KEY-CORPORATION-A")]
    [Property("Rule", "BL-02")]
    public async Task UnknownEmptyOrDifferentlyCasedKey_Returns401(string key)
    {
        var response = await _client.SendAsync(WhoAmI(key));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test, Property("Rule", "BL-02")]
    public async Task RepeatedKeyHeader_Returns401()
    {
        var request = WhoAmI(SeededCorporations.ApiKeyA);
        request.Headers.TryAddWithoutValidation("X-Api-Key", SeededCorporations.ApiKeyB);

        var response = await _client.SendAsync(request);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [TestCase(SeededCorporations.ApiKeyA, "a0000000-0000-0000-0000-00000000000a")]
    [TestCase(SeededCorporations.ApiKeyB, "b0000000-0000-0000-0000-00000000000b")]
    [Property("Rule", "BL-01")]
    public async Task ValidKey_ResolvesTheCorporationOfThatKey(string key, string expectedCorporationId)
    {
        var response = await _client.SendAsync(WhoAmI(key));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(body.GetProperty("corporationId").GetGuid(), Is.EqualTo(Guid.Parse(expectedCorporationId)));
    }

    [Test, Property("Rule", "BL-01")]
    public async Task UnknownRouteWithoutKey_Returns401_SoRoutesAreNotRevealed()
    {
        // Secure by default: only /health and /openapi opt out of the key, everything else answers 401 first.
        var response = await _client.GetAsync("/api/does-not-exist");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test, Property("Rule", "BL-86")]
    public async Task InvalidBodyWithoutKey_Returns401Before400()
    {
        // Order of checks (section 10.1): authentication always comes before body validation.
        using var content = new StringContent("{ not json", Encoding.UTF8, "application/json");

        var response = await _client.PostAsync("/api/test/whoami", content);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test, Property("Rule", "NFR-14")]
    public async Task ApiKeys_AreNeverWrittenToLogs()
    {
        await _client.SendAsync(WhoAmI(SeededCorporations.ApiKeyA));
        await _client.SendAsync(WhoAmI("some-wrong-secret-key"));

        var everything = string.Join('\n', _factory.Logs.Entries.Select(e => e.Message + " " + string.Join(' ', e.Scopes)));
        Assert.That(everything, Does.Not.Contain(SeededCorporations.ApiKeyA));
        Assert.That(everything, Does.Not.Contain("some-wrong-secret-key"));
        Assert.That(_factory.Logs.Entries, Is.Not.Empty, "the capture must be working for this test to mean anything");
    }
}
