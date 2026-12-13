using System.Net.Http.Json;
using System.Net;
using System.Text.Json;
using DamageAssessment.Api.AssessmentRequests.Contracts;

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

    private JsonElement Operation(string path, string method) => _document.GetProperty("paths").GetProperty(path).GetProperty(method);

    private static bool HasResponses(JsonElement operation, params string[] codes) =>
        codes.All(code => operation.GetProperty("responses").TryGetProperty(code, out _));

    private static bool HasHeader(JsonElement operation, string code, string header) =>
        operation.GetProperty("responses").GetProperty(code).TryGetProperty("headers", out var headers) && headers.TryGetProperty(header, out _);

    [Test, Property("Rule", "FR-22"), Property("Rule", "BL-86")]
    public void CreateOperation_DocumentsTheBody_TheStatusCodes_AndTheResponseHeaders()
    {
        var operation = Operation("/api/assessment-requests", "post");

        var bodySchema = operation.GetProperty("requestBody").GetProperty("content").GetProperty("application/json").GetProperty("schema");
        Assert.That(bodySchema.GetProperty("$ref").GetString(), Does.EndWith("/CreateAssessmentRequestBody"));
        Assert.That(
            operation.GetProperty("requestBody").GetProperty("content").EnumerateObject().Select(c => c.Name),
            Is.EqualTo(new[] { "application/json" }),
            "the body is documented as JSON only even though the server accepts any content type (no [Consumes])");
        Assert.That(operation.GetProperty("requestBody").GetProperty("required").GetBoolean(), Is.True);
        Assert.That(HasResponses(operation, "200", "201", "400", "401", "409", "413"), Is.True);
        Assert.That(HasHeader(operation, "201", "ETag"), Is.True);
        Assert.That(HasHeader(operation, "201", "Location"), Is.True);
        Assert.That(HasHeader(operation, "200", "ETag"), Is.True);
        Assert.That(HasHeader(operation, "200", "Location"), Is.False, "only a created request has a new location");
        Assert.That(
            operation.GetProperty("responses").GetProperty("409").GetProperty("content").TryGetProperty("application/problem+json", out _),
            Is.True);
    }

    [Test, Property("Rule", "FR-22"), Property("Rule", "BL-80")]
    public void GetOperation_DocumentsTheIdAndTheETag()
    {
        var operation = Operation("/api/assessment-requests/{id}", "get");

        var id = operation.GetProperty("parameters").EnumerateArray().Single(p => p.GetProperty("name").GetString() == "id");
        Assert.That(id.GetProperty("in").GetString(), Is.EqualTo("path"));
        Assert.That(id.GetProperty("schema").GetProperty("format").GetString(), Is.EqualTo("uuid"));
        Assert.That(HasResponses(operation, "200", "401", "404"), Is.True);
        Assert.That(HasHeader(operation, "200", "ETag"), Is.True);
    }

    [Test, Property("Rule", "FR-16"), Property("Rule", "BL-81"), Property("Rule", "BL-82"), Property("Rule", "BL-83")]
    public void ListOperation_DocumentsTheQueryParameters_TheResponseShape_AndTheErrors()
    {
        var operation = Operation("/api/assessment-requests", "get");

        var parameters = operation.GetProperty("parameters").EnumerateArray().ToList();
        Assert.That(
            parameters.Select(p => p.GetProperty("name").GetString()),
            Is.EquivalentTo(new[] { "status", "route", "countryCode", "createdFrom", "createdTo", "pageSize", "cursor" }));
        Assert.That(parameters.Select(p => p.GetProperty("in").GetString()), Is.All.EqualTo("query"));
        Assert.That(parameters.Where(p => p.TryGetProperty("required", out var required) && required.GetBoolean()), Is.Empty, "all optional");
        Assert.That(HasResponses(operation, "200", "400", "401"), Is.True);
        Assert.That(
            operation.GetProperty("responses").GetProperty("400").GetProperty("content").TryGetProperty("application/problem+json", out _),
            Is.True);

        var ok = operation.GetProperty("responses").GetProperty("200").GetProperty("content").GetProperty("application/json").GetProperty("schema");
        Assert.That(ok.GetProperty("$ref").GetString(), Does.EndWith("/AssessmentRequestListResponse"));
        var list = Schema("AssessmentRequestListResponse").GetProperty("properties");
        Assert.That(list.GetProperty("items").GetProperty("items").GetProperty("$ref").GetString(), Does.EndWith("/AssessmentRequestResponse"));
        Assert.That(list.TryGetProperty("nextCursor", out _), Is.True);
    }

    [TestCase("/api/assessment-requests/{id}/documents", "AddDocumentsBody")]
    [TestCase("/api/assessment-requests/{id}/transitions", "TransitionBody")]
    [Property("Rule", "FR-22"), Property("Rule", "BL-70"), Property("Rule", "BL-67")]
    public void ChangeOperations_DocumentTheBody_IfMatch_ETag_AndEveryOrderOfChecksStatus(string path, string bodyName)
    {
        var operation = Operation(path, "post");

        var bodySchema = operation.GetProperty("requestBody").GetProperty("content").GetProperty("application/json").GetProperty("schema");
        Assert.That(bodySchema.GetProperty("$ref").GetString(), Does.EndWith("/" + bodyName));
        var ifMatch = operation.GetProperty("parameters").EnumerateArray().Single(p => p.GetProperty("name").GetString() == "If-Match");
        Assert.That(ifMatch.GetProperty("in").GetString(), Is.EqualTo("header"));
        Assert.That(ifMatch.GetProperty("required").GetBoolean(), Is.True);
        Assert.That(HasResponses(operation, "200", "400", "401", "404", "409", "412", "413", "428"), Is.True);
        Assert.That(HasHeader(operation, "200", "ETag"), Is.True);
        Assert.That(
            operation.GetProperty("responses").GetProperty("428").GetProperty("content").TryGetProperty("application/problem+json", out _),
            Is.True);
    }

    [Test, Property("Rule", "FR-22"), Property("Rule", "BL-76")]
    public void HistoryOperation_DocumentsTheItemsAndTheEntryFields()
    {
        var operation = Operation("/api/assessment-requests/{id}/history", "get");

        Assert.That(HasResponses(operation, "200", "401", "404"), Is.True);
        var entry = Schema("HistoryEntryResponse").GetProperty("properties");
        foreach (var field in new[] { "version", "occurredAtUtc", "trigger", "statusBefore", "statusAfter", "routeBefore", "routeAfter" })
        {
            Assert.That(entry.TryGetProperty(field, out _), Is.True, field);
        }

        Assert.That(
            EnumValues(entry.GetProperty("trigger")),
            Is.EqualTo(new[] { "Created", "DocumentsAdded", "Started", "Completed", "Cancelled" }));
    }

    [Test, Property("Rule", "BL-87")]
    public void ProblemDetailsSchema_DocumentsTheErrorCode()
    {
        var properties = Schema("ApiProblemDetails").GetProperty("properties");

        Assert.That(properties.TryGetProperty("code", out _), Is.True);
        Assert.That(properties.TryGetProperty("traceId", out _), Is.True);
    }
}
