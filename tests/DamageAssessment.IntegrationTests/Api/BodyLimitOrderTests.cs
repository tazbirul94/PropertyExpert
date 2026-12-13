using System.Net;

namespace DamageAssessment.IntegrationTests;

/// <summary>
/// The body size limit (413) is applied after authentication, the tenant-scoped lookup and the preconditions
/// (BL-89, section 10.1): 401, 404, 428, 412, then 413, 400, 409.
/// </summary>
[TestFixture]
public sealed class BodyLimitOrderTests : ApiTestFixtureBase
{
    private static readonly string Oversized = new string(' ', 70 * 1024) + "{}";

    private Task<HttpResponseMessage> Post(string endpoint, string? apiKey, Guid id, string? ifMatch) =>
        LifecycleRequests.PostRawAsync(Client, apiKey, $"{IntakeRequests.Path}/{id}/{endpoint}", ifMatch, Oversized);

    [TestCase("documents")]
    [TestCase("transitions")]
    [Property("Rule", "BL-89"), Property("Rule", "BL-06")]
    public async Task OversizedBody_WithoutApiKey_Returns401(string endpoint)
    {
        var (id, etag) = await LifecycleRequests.CreateOpenAsync(Client);

        var response = await Post(endpoint, null, id, etag);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [TestCase("documents")]
    [TestCase("transitions")]
    [Property("Rule", "BL-89"), Property("Rule", "BL-03")]
    public async Task OversizedBody_ForAnUnknownOrForeignRequest_Returns404(string endpoint)
    {
        var (foreignId, etag) = await LifecycleRequests.CreateOpenAsync(Client, SeededCorporations.ApiKeyB);

        var unknown = await Post(endpoint, SeededCorporations.ApiKeyA, Guid.NewGuid(), null);
        var foreign = await Post(endpoint, SeededCorporations.ApiKeyA, foreignId, etag);

        Assert.That(unknown.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That(foreign.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [TestCase("documents")]
    [TestCase("transitions")]
    [Property("Rule", "BL-89"), Property("Rule", "BL-70")]
    public async Task OversizedBody_WithoutIfMatch_Returns428(string endpoint)
    {
        var (id, _) = await LifecycleRequests.CreateOpenAsync(Client);

        var response = await Post(endpoint, SeededCorporations.ApiKeyA, id, null);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.PreconditionRequired));
    }

    [TestCase("documents")]
    [TestCase("transitions")]
    [Property("Rule", "BL-89"), Property("Rule", "BL-70")]
    public async Task OversizedBody_WithAStaleIfMatch_Returns412(string endpoint)
    {
        var (id, _) = await LifecycleRequests.CreateOpenAsync(Client);

        var response = await Post(endpoint, SeededCorporations.ApiKeyA, id, "\"99\"");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.PreconditionFailed));
    }

    [TestCase("documents")]
    [TestCase("transitions")]
    [Property("Rule", "BL-89"), Property("Rule", "BL-87")]
    public async Task OversizedBody_WithAllPreconditionsMet_Returns413_AndChangesNothing(string endpoint)
    {
        var (id, etag) = await LifecycleRequests.CreateOpenAsync(Client);

        var response = await Post(endpoint, SeededCorporations.ApiKeyA, id, etag);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.RequestEntityTooLarge));
        Assert.That(await LifecycleRequests.CodeAsync(response), Is.EqualTo("payload_too_large"));
        Assert.That((await IntakeRequests.GetAsync(Client, SeededCorporations.ApiKeyA, id)).Headers.ETag?.Tag, Is.EqualTo(etag));
    }

    [Test, Property("Rule", "BL-89")]
    public async Task OversizedBody_BeatsTheStatusCheck_409_AndTheBodyCheck_400()
    {
        var (id, etag) = await LifecycleRequests.CreateOpenAsync(Client);
        etag = (await LifecycleRequests.TransitionAsync(Client, SeededCorporations.ApiKeyA, id, etag, "Cancel")).Headers.ETag!.Tag;

        var response = await Post("documents", SeededCorporations.ApiKeyA, id, etag);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.RequestEntityTooLarge), "the request is Cancelled (409) but the body is checked first");
    }

    [Test, Property("Rule", "BL-89")]
    public async Task OversizedChunkedBody_IsRefusedToo_WithoutAContentLength()
    {
        var (id, etag) = await LifecycleRequests.CreateOpenAsync(Client);
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{IntakeRequests.Path}/{id}/transitions")
        {
            Content = new StreamContent(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(Oversized))),
        };
        request.Headers.Add("X-Api-Key", SeededCorporations.ApiKeyA);
        request.Headers.TryAddWithoutValidation("If-Match", etag);
        request.Headers.TransferEncodingChunked = true;

        var response = await Client.SendAsync(request);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.RequestEntityTooLarge));
    }
}
