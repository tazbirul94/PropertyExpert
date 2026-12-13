using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace DamageAssessment.IntegrationTests;

[TestFixture]
public sealed class CorrelationIdTests : IDisposable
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

    private static HttpRequestMessage Authenticated(string? correlationId)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/test/whoami");
        request.Headers.Add("X-Api-Key", SeededCorporations.ApiKeyA);
        if (correlationId is not null)
        {
            request.Headers.TryAddWithoutValidation("X-Correlation-Id", correlationId);
        }

        return request;
    }

    [Test, Property("Rule", "NFR-07")]
    public async Task SuppliedCorrelationId_IsEchoed_AndAttachedToLogLines()
    {
        var response = await _client.SendAsync(Authenticated("order-42.retry_1"));

        Assert.That(response.Headers.GetValues("X-Correlation-Id"), Is.EqualTo(new[] { "order-42.retry_1" }));
        var probeLine = _factory.Logs.Entries.Single(e => e.Message == "Probe reached");
        var scope = probeLine.Scopes.OfType<IReadOnlyDictionary<string, object>>().Single(s => s.ContainsKey("CorrelationId"));
        Assert.That(scope["CorrelationId"], Is.EqualTo("order-42.retry_1"));
    }

    [Test, Property("Rule", "NFR-07")]
    public async Task MissingCorrelationId_IsGenerated_AndDiffersPerRequest()
    {
        var first = await _client.SendAsync(Authenticated(null));
        var second = await _client.SendAsync(Authenticated(null));

        var firstId = first.Headers.GetValues("X-Correlation-Id").Single();
        var secondId = second.Headers.GetValues("X-Correlation-Id").Single();
        Assert.That(firstId, Is.Not.Empty);
        Assert.That(firstId, Is.Not.EqualTo(secondId));
    }

    [TestCase("has spaces in it")]
    [TestCase("semi;colon")]
    [TestCase("this-id-is-far-too-long-0123456789-0123456789-0123456789-0123456789-0123456789")]
    [Property("Rule", "NFR-07")]
    public async Task UnsafeCorrelationId_IsReplacedByAGeneratedOne(string unsafeId)
    {
        var response = await _client.SendAsync(Authenticated(unsafeId));

        Assert.That(response.Headers.GetValues("X-Correlation-Id").Single(), Is.Not.EqualTo(unsafeId).And.Not.Empty);
    }

    [Test, Property("Rule", "NFR-07")]
    public async Task ProblemDetails_CarryTheCorrelationId_AsTraceId()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/test/whoami");
        request.Headers.Add("X-Correlation-Id", "trace-me-7");

        var response = await _client.SendAsync(request);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(body.GetProperty("traceId").GetString(), Is.EqualTo("trace-me-7"));
        Assert.That(response.Headers.GetValues("X-Correlation-Id"), Is.EqualTo(new[] { "trace-me-7" }));
    }

    [Test, Property("Rule", "NFR-07")]
    public async Task CorrelationId_IsAlsoReturnedOnAnonymousEndpoints()
    {
        var response = await _client.GetAsync("/health");

        Assert.That(response.Headers.Contains("X-Correlation-Id"), Is.True);
    }
}
