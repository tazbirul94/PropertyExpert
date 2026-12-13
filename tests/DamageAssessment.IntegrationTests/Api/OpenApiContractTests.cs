using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace DamageAssessment.IntegrationTests;

/// <summary>
/// Contract of the generated OpenAPI document (Plan decision 13a, T-15). Operation-level checks (request bodies,
/// If-Match, ETag, error responses per endpoint) are added with the endpoints in Phases 4-6.
/// </summary>
[TestFixture]
public sealed class OpenApiContractTests : IDisposable
{
    private TestApiFactory _factory = null!;
    private JsonElement _document;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        _factory = new TestApiFactory();
        using var client = _factory.CreateClient();
        var response = await client.GetAsync("/openapi/v1.json");
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), "the document is served without an API key (BL-06)");
        _document = await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown() => Dispose();

    public void Dispose() => _factory.Dispose();

    private JsonElement Schema(string name) => _document.GetProperty("components").GetProperty("schemas").GetProperty(name);

    private static string[] Strings(JsonElement array) => [.. array.EnumerateArray().Select(e => e.GetString()!)];

    private string[] EnumValues(JsonElement schema)
    {
        // An enum may be inlined or referenced through components.
        if (schema.TryGetProperty("$ref", out var reference))
        {
            var name = reference.GetString()!.Split('/')[^1];
            return Strings(Schema(name).GetProperty("enum"));
        }

        return Strings(schema.GetProperty("enum"));
    }

    [Test, Property("Rule", "FR-22")]
    public void Document_DeclaresTheApiKeyScheme_AndRequiresItByDefault()
    {
        var scheme = _document.GetProperty("components").GetProperty("securitySchemes").EnumerateObject().Single().Value;

        Assert.That(scheme.GetProperty("type").GetString(), Is.EqualTo("apiKey"));
        Assert.That(scheme.GetProperty("in").GetString(), Is.EqualTo("header"));
        Assert.That(scheme.GetProperty("name").GetString(), Is.EqualTo("X-Api-Key"));
        Assert.That(_document.GetProperty("security").GetArrayLength(), Is.EqualTo(1));
    }

    [Test, Property("Rule", "FR-22"), Property("Rule", "BL-20")]
    public void CreateRequestBody_ListsRequiredFields_AndTheAllowedEnumValues()
    {
        var schema = Schema("CreateAssessmentRequestBody");

        Assert.That(
            Strings(schema.GetProperty("required")),
            Is.EquivalentTo(new[] { "externalOrderId", "countryCode", "currency", "estimatedDamageAmount", "damageType", "incidentDate" }));
        var properties = schema.GetProperty("properties");
        Assert.That(EnumValues(properties.GetProperty("damageType")), Is.EquivalentTo(new[] { "Water", "Fire", "Storm", "Glass", "Other" }));
        Assert.That(
            EnumValues(properties.GetProperty("documents").GetProperty("items")),
            Is.EquivalentTo(new[] { "Invoice", "CostEstimate", "DamagePhoto", "Other" }));
        Assert.That(properties.TryGetProperty("isEmergency", out _), Is.True);
    }

    [Test, Property("Rule", "FR-22")]
    public void AddDocumentsBody_RequiresDocuments()
    {
        var schema = Schema("AddDocumentsBody");

        Assert.That(Strings(schema.GetProperty("required")), Is.EqualTo(new[] { "documents" }));
        Assert.That(
            EnumValues(schema.GetProperty("properties").GetProperty("documents").GetProperty("items")),
            Is.EquivalentTo(new[] { "Invoice", "CostEstimate", "DamagePhoto", "Other" }));
    }

    [Test, Property("Rule", "FR-22"), Property("Rule", "BL-65")]
    public void TransitionBody_RequiresAnAction_WithTheThreeAllowedValues()
    {
        var schema = Schema("TransitionBody");

        Assert.That(Strings(schema.GetProperty("required")), Is.EqualTo(new[] { "action" }));
        Assert.That(
            EnumValues(schema.GetProperty("properties").GetProperty("action")),
            Is.EquivalentTo(new[] { "Start", "Complete", "Cancel" }));
    }

    [Test, Property("Rule", "BL-87")]
    public void ProblemDetailsSchema_DocumentsTheErrorCode()
    {
        var properties = Schema("ApiProblemDetails").GetProperty("properties");

        Assert.That(properties.TryGetProperty("code", out _), Is.True);
        Assert.That(properties.TryGetProperty("traceId", out _), Is.True);
    }
}
