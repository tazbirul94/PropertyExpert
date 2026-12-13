using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace DamageAssessment.IntegrationTests;

[TestFixture]
public sealed class GetAssessmentRequestTests : IDisposable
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

    private async Task<Guid> CreateAsync(string apiKey)
    {
        var response = await IntakeRequests.PostAsync(_client, apiKey, IntakeRequests.Valid());
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    [Test, Property("Rule", "BL-80"), Property("Rule", "BL-72")]
    public async Task Get_ReturnsTheRequest_WithItsETag()
    {
        var id = await CreateAsync(SeededCorporations.ApiKeyA);

        var response = await IntakeRequests.GetAsync(_client, SeededCorporations.ApiKeyA, id);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(response.Headers.ETag?.Tag, Is.EqualTo("\"1\""));
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(body.GetProperty("id").GetGuid(), Is.EqualTo(id));
        Assert.That(body.GetProperty("externalOrderId").GetString(), Is.EqualTo("ORD-2026-001"));
        Assert.That(body.GetProperty("status").GetString(), Is.EqualTo("Open"));
    }

    [Test, Property("Rule", "BL-03")]
    public async Task AnotherCorporationsRequest_Is404_NeverForbidden()
    {
        var idOfA = await CreateAsync(SeededCorporations.ApiKeyA);

        var asB = await IntakeRequests.GetAsync(_client, SeededCorporations.ApiKeyB, idOfA);

        Assert.That(asB.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        var problem = await asB.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(problem.GetProperty("code").GetString(), Is.EqualTo("not_found"));
        Assert.That(problem.GetProperty("traceId").GetString(), Is.Not.Empty);
    }

    [Test, Property("Rule", "BL-03")]
    public async Task UnknownId_Is404_WithTheSameBodyAsAnotherTenantsId()
    {
        var idOfA = await CreateAsync(SeededCorporations.ApiKeyA);

        var otherTenant = await IntakeRequests.GetAsync(_client, SeededCorporations.ApiKeyB, idOfA);
        var unknown = await IntakeRequests.GetAsync(_client, SeededCorporations.ApiKeyB, Guid.NewGuid());

        Assert.That(unknown.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That(otherTenant.StatusCode, Is.EqualTo(unknown.StatusCode));
        var a = await otherTenant.Content.ReadFromJsonAsync<JsonElement>();
        var b = await unknown.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(a.GetProperty("code").GetString(), Is.EqualTo(b.GetProperty("code").GetString()));
        Assert.That(a.GetProperty("detail").GetString(), Is.EqualTo(b.GetProperty("detail").GetString()), "nothing reveals that the id exists");
    }

    [Test, Property("Rule", "BL-02")]
    public async Task WithoutKey_Is401()
    {
        var id = await CreateAsync(SeededCorporations.ApiKeyA);

        var response = await IntakeRequests.GetAsync(_client, null, id);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test, Property("Rule", "BL-80")]
    public async Task NotAGuid_IsNotFound()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/assessment-requests/not-a-guid");
        request.Headers.Add("X-Api-Key", SeededCorporations.ApiKeyA);

        var response = await _client.SendAsync(request);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }
}
