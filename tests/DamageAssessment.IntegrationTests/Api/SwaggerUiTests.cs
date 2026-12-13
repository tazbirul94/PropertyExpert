using System.Net;
using System.Text.Json;

namespace DamageAssessment.IntegrationTests;

/// <summary>
/// Swagger UI is a static page that renders the built-in OpenAPI document for manual testing (decision 27). It is on only
/// where <c>Swagger:Enabled</c> is true (development, local compose); the document stays the native one.
/// </summary>
[TestFixture]
public class SwaggerUiTests
{
    [Test, Property("Rule", "FR-22")]
    public async Task SwaggerUi_WhenEnabled_IsAnonymous_AndPointsAtTheNativeOpenApiDocument()
    {
        await using var factory = new TestApiFactory().WithWebHostBuilder(builder => builder.UseSetting("Swagger:Enabled", "true"));
        using var client = factory.CreateClient();

        var page = await client.GetAsync("/swagger/index.html");
        var script = await client.GetAsync("/swagger/index.js"); // carries the configured document URL
        var document = await client.GetAsync("/openapi/v1.json");

        Assert.That(page.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await page.Content.ReadAsStringAsync(), Does.Contain("swagger-ui"));
        Assert.That(script.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await script.Content.ReadAsStringAsync(), Does.Contain("\"url\":\"/openapi/v1.json\""), "configured with the native document, not the sample one");
        Assert.That(document.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [Test, Property("Rule", "FR-22")]
    public async Task SwaggerUi_WhenDisabled_IsNotServed()
    {
        await using var factory = new TestApiFactory().WithWebHostBuilder(builder => builder.UseSetting("Swagger:Enabled", "false"));
        using var client = factory.CreateClient();

        var page = await client.GetAsync("/swagger/index.html");

        Assert.That(page.StatusCode, Is.Not.EqualTo(HttpStatusCode.OK));
    }

    [Test, Property("Rule", "FR-22")]
    public async Task TheDocumentSwaggerUiRenders_OffersTheApiKeyForTryItOut_AndEveryOperation()
    {
        await using var factory = new TestApiFactory().WithWebHostBuilder(builder => builder.UseSetting("Swagger:Enabled", "true"));
        using var client = factory.CreateClient();

        using var document = JsonDocument.Parse(await client.GetStringAsync("/openapi/v1.json"));

        var scheme = document.RootElement.GetProperty("components").GetProperty("securitySchemes").EnumerateObject().Single().Value;
        Assert.That(scheme.GetProperty("type").GetString(), Is.EqualTo("apiKey"));
        Assert.That(scheme.GetProperty("in").GetString(), Is.EqualTo("header"));
        Assert.That(scheme.GetProperty("name").GetString(), Is.EqualTo("X-Api-Key"));
        var operations = document.RootElement.GetProperty("paths").EnumerateObject().Where(p => p.Name.StartsWith("/api/assessment-requests", StringComparison.Ordinal)).SelectMany(p => p.Value.EnumerateObject()).Select(o => o.Name).Count();
        Assert.That(operations, Is.EqualTo(6), "create, list, get, history, documents, transition");
    }
}
