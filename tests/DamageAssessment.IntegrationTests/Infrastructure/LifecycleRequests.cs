using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace DamageAssessment.IntegrationTests;

/// <summary>Calls on an existing request: documents, transitions and history, with an optional <c>If-Match</c>.</summary>
internal static class LifecycleRequests
{
    /// <summary>Creates a request with the given documents and returns its id and ETag.</summary>
    public static async Task<(Guid Id, string ETag)> CreateAsync(
        HttpClient client, string apiKey = SeededCorporations.ApiKeyA, string orderId = "ORD-L-1", params string[] documents)
    {
        var body = IntakeRequests.Valid();
        body["externalOrderId"] = orderId;
        body["documents"] = IntakeRequests.Documents(documents);
        var response = await IntakeRequests.PostAsync(client, apiKey, body);
        response.EnsureSuccessStatusCode();
        var created = await response.Content.ReadFromJsonAsync<JsonElement>();
        return (created.GetProperty("id").GetGuid(), response.Headers.ETag!.Tag);
    }

    /// <summary>A request that photo and invoice route to AutomaticReview, status Open.</summary>
    public static Task<(Guid Id, string ETag)> CreateOpenAsync(HttpClient client, string apiKey = SeededCorporations.ApiKeyA, string orderId = "ORD-L-1") =>
        CreateAsync(client, apiKey, orderId, "DamagePhoto", "Invoice");

    /// <summary>No documents: ManualReview, status AwaitingDocuments.</summary>
    public static Task<(Guid Id, string ETag)> CreateAwaitingAsync(HttpClient client, string apiKey = SeededCorporations.ApiKeyA, string orderId = "ORD-L-1") =>
        CreateAsync(client, apiKey, orderId);

    public static Task<HttpResponseMessage> AddDocumentsAsync(HttpClient client, string? apiKey, Guid id, string? ifMatch, params string[] documents) =>
        PostRawAsync(client, apiKey, $"{IntakeRequests.Path}/{id}/documents", ifMatch, new JsonObject { ["documents"] = IntakeRequests.Documents(documents) }.ToJsonString());

    public static Task<HttpResponseMessage> TransitionAsync(HttpClient client, string? apiKey, Guid id, string? ifMatch, string action) =>
        PostRawAsync(client, apiKey, $"{IntakeRequests.Path}/{id}/transitions", ifMatch, new JsonObject { ["action"] = action }.ToJsonString());

    public static Task<HttpResponseMessage> PostRawAsync(HttpClient client, string? apiKey, string path, string? ifMatch, string rawBody)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = new StringContent(rawBody, Encoding.UTF8, "application/json") };
        if (ifMatch is not null)
        {
            request.Headers.TryAddWithoutValidation("If-Match", ifMatch);
        }

        if (apiKey is not null)
        {
            request.Headers.Add("X-Api-Key", apiKey);
        }

        return client.SendAsync(request);
    }

    public static Task<HttpResponseMessage> HistoryAsync(HttpClient client, string? apiKey, Guid id)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, $"{IntakeRequests.Path}/{id}/history");
        if (apiKey is not null)
        {
            request.Headers.Add("X-Api-Key", apiKey);
        }

        return client.SendAsync(request);
    }

    public static async Task<string> CodeAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()!;
}
