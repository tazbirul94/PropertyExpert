using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace DamageAssessment.IntegrationTests;

[TestFixture]
public class ProblemDetailsTests
{
    [Test, Property("Rule", "BL-87")]
    public async Task UnknownRoute_Returns404ProblemDetails_WithStableCode()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();

        using var request = new HttpRequestMessage(HttpMethod.Get, "/does-not-exist");
        request.Headers.Add("X-Api-Key", SeededCorporations.ApiKeyA);

        var response = await client.SendAsync(request);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That(response.Content.Headers.ContentType?.MediaType, Is.EqualTo("application/problem+json"));
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(body.GetProperty("code").GetString(), Is.EqualTo("not_found"));
        Assert.That(body.GetProperty("status").GetInt32(), Is.EqualTo(404));
    }

    [Test, Property("Rule", "BL-20")]
    public async Task ControllerResponses_SerializeEnumsByName()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/test/enum");
        request.Headers.Add("X-Api-Key", SeededCorporations.ApiKeyA);

        var response = await client.SendAsync(request);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(body.GetProperty("status").GetString(), Is.EqualTo("AwaitingDocuments"));
        Assert.That(body.GetProperty("route").GetString(), Is.EqualTo("ManualReview"));
    }

    [Test, Property("Rule", "BL-88")]
    public async Task UnmappedFrameworkStatus_UsesTheFallbackErrorCode()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/test/enum");
        request.Headers.Add("X-Api-Key", SeededCorporations.ApiKeyA);

        var response = await client.SendAsync(request);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.MethodNotAllowed));
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(body.GetProperty("code").GetString(), Is.EqualTo("error"));
    }

    [Test, Property("Rule", "BL-87")]
    public async Task UnhandledException_Returns500ProblemDetails_WithoutLeakingDetails()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/test/boom");
        request.Headers.Add("X-Api-Key", SeededCorporations.ApiKeyA);

        var response = await client.SendAsync(request);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.InternalServerError));
        Assert.That(response.Content.Headers.ContentType?.MediaType, Is.EqualTo("application/problem+json"));
        var text = await response.Content.ReadAsStringAsync();
        Assert.That(text, Does.Not.Contain("secret internal detail"));
        Assert.That(JsonDocument.Parse(text).RootElement.GetProperty("code").GetString(), Is.EqualTo("internal_error"));
        Assert.That(factory.Logs.Entries.Any(e => e.Level == LogLevel.Error), Is.True, "the failure must still be logged");
    }
}
