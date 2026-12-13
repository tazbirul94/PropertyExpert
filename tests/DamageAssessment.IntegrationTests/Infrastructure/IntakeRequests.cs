using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;

namespace DamageAssessment.IntegrationTests;

/// <summary>Builds intake bodies and sends requests the way a corporation's system would.</summary>
internal static class IntakeRequests
{
    public const string Path = "/api/assessment-requests";

    /// <summary>A valid body for the seeded corporations (incident date is 13 days before the test clock).</summary>
    public static JsonObject Valid() => new()
    {
        ["externalOrderId"] = "ORD-2026-001",
        ["countryCode"] = "DE",
        ["currency"] = "EUR",
        ["estimatedDamageAmount"] = 4200.50m,
        ["damageType"] = "Water",
        ["incidentDate"] = "2026-11-18",
        ["isEmergency"] = false,
        ["documents"] = new JsonArray("DamagePhoto", "Invoice"),
    };

    public static JsonArray Documents(params string[] documents) => new([.. documents.Select(d => (JsonNode?)JsonValue.Create(d))]);

    public static Task<HttpResponseMessage> PostAsync(HttpClient client, string? apiKey, JsonObject body) => PostRawAsync(client, apiKey, body.ToJsonString());

    public static Task<HttpResponseMessage> PostRawAsync(HttpClient client, string? apiKey, string rawBody)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, Path)
        {
            Content = new StringContent(rawBody, Encoding.UTF8, new MediaTypeHeaderValue("application/json")),
        };
        return Send(client, apiKey, request);
    }

    public static Task<HttpResponseMessage> GetAsync(HttpClient client, string? apiKey, Guid id) =>
        Send(client, apiKey, new HttpRequestMessage(HttpMethod.Get, $"{Path}/{id}"));

    /// <summary>Lists with a raw query string, for example <c>status=Open&amp;pageSize=5</c> (no leading question mark).</summary>
    public static Task<HttpResponseMessage> ListAsync(HttpClient client, string? apiKey, string query = "") =>
        Send(client, apiKey, new HttpRequestMessage(HttpMethod.Get, query.Length == 0 ? Path : $"{Path}?{query}"));

    private static Task<HttpResponseMessage> Send(HttpClient client, string? apiKey, HttpRequestMessage request)
    {
        if (apiKey is not null)
        {
            request.Headers.Add("X-Api-Key", apiKey);
        }

        return client.SendAsync(request);
    }
}
