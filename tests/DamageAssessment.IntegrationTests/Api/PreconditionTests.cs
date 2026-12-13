using System.Net;

namespace DamageAssessment.IntegrationTests;

/// <summary>If-Match handling and the order of checks on an existing request (BL-70..BL-72, section 10.1, T-12).</summary>
[TestFixture]
public sealed class PreconditionTests : ApiTestFixtureBase
{
    private const string InvalidActionBody = """{"action":"Nope"}""";

    private Task<HttpResponseMessage> Transition(string? apiKey, Guid id, string? ifMatch, string body = """{"action":"Start"}""") =>
        LifecycleRequests.PostRawAsync(Client, apiKey, $"{IntakeRequests.Path}/{id}/transitions", ifMatch, body);

    [Test, Property("Rule", "BL-70")]
    public async Task MissingIfMatch_Returns428_ForBothChangingEndpoints()
    {
        var (id, _) = await LifecycleRequests.CreateOpenAsync(Client);

        var transition = await LifecycleRequests.TransitionAsync(Client, SeededCorporations.ApiKeyA, id, null, "Start");
        var documents = await LifecycleRequests.AddDocumentsAsync(Client, SeededCorporations.ApiKeyA, id, null, "Invoice");

        Assert.That(transition.StatusCode, Is.EqualTo(HttpStatusCode.PreconditionRequired));
        Assert.That(documents.StatusCode, Is.EqualTo(HttpStatusCode.PreconditionRequired));
        Assert.That(await LifecycleRequests.CodeAsync(transition), Is.EqualTo("precondition_required"));
    }

    [TestCase("")]
    [TestCase("   ")]
    [Property("Rule", "BL-70")]
    public async Task EmptyIfMatch_CountsAsMissing_Returns428(string ifMatch)
    {
        var (id, _) = await LifecycleRequests.CreateOpenAsync(Client);

        var response = await LifecycleRequests.TransitionAsync(Client, SeededCorporations.ApiKeyA, id, ifMatch, "Start");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.PreconditionRequired));
    }

    [Test, Property("Rule", "BL-70"), Property("Rule", "BL-71")]
    public async Task StaleIfMatch_Returns412_AndChangesNothing()
    {
        var (id, etag) = await LifecycleRequests.CreateOpenAsync(Client);
        await LifecycleRequests.AddDocumentsAsync(Client, SeededCorporations.ApiKeyA, id, etag, "Invoice");

        var response = await LifecycleRequests.TransitionAsync(Client, SeededCorporations.ApiKeyA, id, etag, "Start");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.PreconditionFailed));
        Assert.That(await LifecycleRequests.CodeAsync(response), Is.EqualTo("precondition_failed"));
        Assert.That((await IntakeRequests.GetAsync(Client, SeededCorporations.ApiKeyA, id)).Headers.ETag?.Tag, Is.EqualTo("\"2\""));
        Assert.That(await OutboxRows.ReadAsync(id), Has.Count.EqualTo(1), "a rejected change leaves no event (BL-91)");
    }

    [TestCase("*")]
    [TestCase("1")]
    [TestCase("W/\"1\"")]
    [TestCase("\"abc\"")]
    [TestCase("\"1\", \"2\"")]
    [TestCase("\"01\"")]
    [Property("Rule", "BL-72")]
    public async Task IfMatchThatIsNotExactlyTheQuotedVersion_Returns412(string ifMatch)
    {
        var (id, _) = await LifecycleRequests.CreateOpenAsync(Client);

        var response = await LifecycleRequests.TransitionAsync(Client, SeededCorporations.ApiKeyA, id, ifMatch, "Start");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.PreconditionFailed));
    }

    [Test, Property("Rule", "BL-70")]
    public async Task EtagFromTheCreateResponse_IsAcceptedAsIfMatch()
    {
        var (id, etag) = await LifecycleRequests.CreateOpenAsync(Client);

        var response = await LifecycleRequests.TransitionAsync(Client, SeededCorporations.ApiKeyA, id, etag, "Start");

        Assert.That(etag, Is.EqualTo("\"1\""));
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [Test, Property("Rule", "BL-87"), Property("Rule", "FR-20")]
    public async Task Order_401_BeforeEverything()
    {
        var (id, _) = await LifecycleRequests.CreateOpenAsync(Client);

        var response = await Transition(null, id, null, InvalidActionBody);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test, Property("Rule", "BL-03"), Property("Rule", "FR-20")]
    public async Task Order_404_BeforeIfMatch_ForUnknownAndForeignIds()
    {
        var (foreignId, etag) = await LifecycleRequests.CreateOpenAsync(Client, SeededCorporations.ApiKeyB);

        var unknown = await Transition(SeededCorporations.ApiKeyA, Guid.NewGuid(), null, InvalidActionBody);
        var foreign = await Transition(SeededCorporations.ApiKeyA, foreignId, etag, """{"action":"Start"}""");
        var foreignDocuments = await LifecycleRequests.AddDocumentsAsync(Client, SeededCorporations.ApiKeyA, foreignId, null, "Invoice");

        Assert.That(unknown.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That(foreign.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That(foreignDocuments.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That((await IntakeRequests.GetAsync(Client, SeededCorporations.ApiKeyB, foreignId)).Headers.ETag?.Tag, Is.EqualTo(etag));
    }

    [Test, Property("Rule", "FR-20")]
    public async Task Order_428_BeforeBodyValidation()
    {
        var (id, _) = await LifecycleRequests.CreateOpenAsync(Client);

        var response = await Transition(SeededCorporations.ApiKeyA, id, null, InvalidActionBody);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.PreconditionRequired));
    }

    [Test, Property("Rule", "FR-20")]
    public async Task Order_412_BeforeBodyValidation()
    {
        var (id, _) = await LifecycleRequests.CreateOpenAsync(Client);

        var response = await Transition(SeededCorporations.ApiKeyA, id, "\"99\"", InvalidActionBody);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.PreconditionFailed));
    }

    [Test, Property("Rule", "FR-20")]
    public async Task Order_400_BeforeTheStatusCheck_409()
    {
        var (id, etag) = await LifecycleRequests.CreateOpenAsync(Client);

        var response = await Transition(SeededCorporations.ApiKeyA, id, etag, InvalidActionBody);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test, Property("Rule", "FR-20")]
    public async Task Order_412_BeforeTheStatusCheck_409()
    {
        var (id, etag) = await LifecycleRequests.CreateOpenAsync(Client);
        await LifecycleRequests.TransitionAsync(Client, SeededCorporations.ApiKeyA, id, etag, "Cancel");

        var stale = await LifecycleRequests.TransitionAsync(Client, SeededCorporations.ApiKeyA, id, etag, "Start");

        Assert.That(stale.StatusCode, Is.EqualTo(HttpStatusCode.PreconditionFailed), "a stale version of a now-terminal request is 412, not 409");
    }
}
