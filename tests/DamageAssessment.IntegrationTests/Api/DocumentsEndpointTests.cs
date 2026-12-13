using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace DamageAssessment.IntegrationTests;

/// <summary>POST /api/assessment-requests/{id}/documents (BL-60..BL-64).</summary>
[TestFixture]
public sealed class DocumentsEndpointTests : ApiTestFixtureBase
{
    [Test, Property("Rule", "BL-61"), Property("Rule", "BL-67"), Property("Rule", "BL-72"), Property("Rule", "BL-90")]
    public async Task Add_InOpen_StoresDocuments_KeepsRoute_BumpsEtag_AndStoresNoEvent()
    {
        var (id, etag) = await LifecycleRequests.CreateOpenAsync(Client);

        var response = await LifecycleRequests.AddDocumentsAsync(Client, SeededCorporations.ApiKeyA, id, etag, "CostEstimate", "DamagePhoto");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(response.Headers.ETag?.Tag, Is.EqualTo("\"2\""));
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(body.GetProperty("status").GetString(), Is.EqualTo("Open"));
        Assert.That(body.GetProperty("route").GetString(), Is.EqualTo("AutomaticReview"));
        Assert.That(body.GetProperty("routingReason").GetString(), Is.EqualTo("RequiredDocumentsPresent"));
        Assert.That(body.GetProperty("documents").EnumerateArray().Select(d => d.GetString()),
            Is.EqualTo(new[] { "DamagePhoto", "Invoice", "CostEstimate", "DamagePhoto" }), "appended in order, duplicates kept (BL-60)");
        Assert.That(await OutboxRows.ReadAsync(id), Has.Count.EqualTo(1), "only the creation event");
    }

    [Test, Property("Rule", "BL-62"), Property("Rule", "BL-53"), Property("Rule", "BL-51"), Property("Rule", "BL-90")]
    public async Task Add_CompletingAwaitingDocuments_GoesToOpenAutomaticReview_AndStoresAStatusEvent()
    {
        var (id, etag) = await LifecycleRequests.CreateAwaitingAsync(Client);

        var response = await LifecycleRequests.AddDocumentsAsync(Client, SeededCorporations.ApiKeyA, id, etag, "DamagePhoto", "CostEstimate");

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(body.GetProperty("status").GetString(), Is.EqualTo("Open"));
        Assert.That(body.GetProperty("route").GetString(), Is.EqualTo("AutomaticReview"));
        Assert.That(body.GetProperty("routingReason").GetString(), Is.EqualTo("LateDocumentsCompleted"));
        Assert.That(body.GetProperty("missingDocuments").GetArrayLength(), Is.EqualTo(0));
        var events = await OutboxRows.ReadAsync(id);
        Assert.That(events.Select(e => (e.Type, e.Sequence)),
            Is.EqualTo(new[] { ("AssessmentRequestCreated", 1), ("AssessmentRequestStatusChanged", 2) }));
    }

    [Test, Property("Rule", "BL-64"), Property("Rule", "BL-90")]
    public async Task Add_PartialDocuments_StayInAwaitingDocuments_AndMissingShrinks()
    {
        var (id, etag) = await LifecycleRequests.CreateAwaitingAsync(Client);

        var response = await LifecycleRequests.AddDocumentsAsync(Client, SeededCorporations.ApiKeyA, id, etag, "DamagePhoto");

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(body.GetProperty("status").GetString(), Is.EqualTo("AwaitingDocuments"));
        Assert.That(body.GetProperty("route").GetString(), Is.EqualTo("ManualReview"));
        Assert.That(body.GetProperty("missingDocuments").EnumerateArray().Select(d => d.GetString()), Is.EqualTo(new[] { "InvoiceOrCostEstimate" }));
        Assert.That(await OutboxRows.ReadAsync(id), Has.Count.EqualTo(1), "no status change, no event");
    }

    [TestCase("Complete")]
    [TestCase("Cancel")]
    [Property("Rule", "BL-61"), Property("Rule", "BL-52")]
    public async Task Add_InATerminalStatus_Returns409DocumentsNotAllowed(string terminalAction)
    {
        var (id, etag) = await LifecycleRequests.CreateOpenAsync(Client);
        if (terminalAction == "Complete")
        {
            etag = (await LifecycleRequests.TransitionAsync(Client, SeededCorporations.ApiKeyA, id, etag, "Start")).Headers.ETag!.Tag;
        }

        etag = (await LifecycleRequests.TransitionAsync(Client, SeededCorporations.ApiKeyA, id, etag, terminalAction)).Headers.ETag!.Tag;

        var response = await LifecycleRequests.AddDocumentsAsync(Client, SeededCorporations.ApiKeyA, id, etag, "Invoice");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        Assert.That(await LifecycleRequests.CodeAsync(response), Is.EqualTo("documents_not_allowed"));
    }

    [Test, Property("Rule", "BL-60"), Property("Rule", "BL-63")]
    public async Task Add_BeyondTwentyInTotal_Returns400_EvenInATerminalStatus()
    {
        var (id, etag) = await LifecycleRequests.CreateAsync(Client, documents: [.. Enumerable.Repeat("Invoice", 19)]);
        var cancelled = await LifecycleRequests.TransitionAsync(Client, SeededCorporations.ApiKeyA, id, etag, "Cancel");
        etag = cancelled.Headers.ETag!.Tag;

        var response = await LifecycleRequests.AddDocumentsAsync(Client, SeededCorporations.ApiKeyA, id, etag, "Invoice", "Invoice");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), "the invalid body is answered before the status (section 10.1)");
        Assert.That(await LifecycleRequests.CodeAsync(response), Is.EqualTo("validation_failed"));
    }

    [Test, Property("Rule", "BL-60")]
    public async Task Add_ExactlyTwentyInTotal_IsAccepted()
    {
        var (id, etag) = await LifecycleRequests.CreateAsync(Client, documents: [.. Enumerable.Repeat("Invoice", 19)]);

        var response = await LifecycleRequests.AddDocumentsAsync(Client, SeededCorporations.ApiKeyA, id, etag, "Invoice");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [TestCase("{}")]
    [TestCase("""{"documents":[]}""")]
    [TestCase("""{"documents":null}""")]
    [TestCase("""{"documents":"Invoice"}""")]
    [TestCase("""{"documents":["Passport"]}""")]
    [TestCase("""{"documents":["invoice"]}""")]
    [TestCase("""{"documents":[1]}""")]
    [Property("Rule", "BL-60"), Property("Rule", "BL-63")]
    public async Task Add_InvalidBody_Returns400_AndChangesNothing(string body)
    {
        var (id, etag) = await LifecycleRequests.CreateOpenAsync(Client);

        var response = await LifecycleRequests.PostRawAsync(Client, SeededCorporations.ApiKeyA, $"{IntakeRequests.Path}/{id}/documents", etag, body);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(await LifecycleRequests.CodeAsync(response), Is.EqualTo("validation_failed"));
        var current = await IntakeRequests.GetAsync(Client, SeededCorporations.ApiKeyA, id);
        Assert.That(current.Headers.ETag?.Tag, Is.EqualTo(etag));
    }

    [TestCase("[]")]
    [TestCase("not json")]
    [Property("Rule", "BL-87")]
    public async Task Add_BodyThatIsNotAJsonObject_Returns400InvalidJson(string body)
    {
        var (id, etag) = await LifecycleRequests.CreateOpenAsync(Client);

        var response = await LifecycleRequests.PostRawAsync(Client, SeededCorporations.ApiKeyA, $"{IntakeRequests.Path}/{id}/documents", etag, body);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(await LifecycleRequests.CodeAsync(response), Is.EqualTo("invalid_json"));
    }

    [Test, Property("Rule", "BL-87")]
    public async Task Add_BodyOver64KiB_Returns413()
    {
        var (id, etag) = await LifecycleRequests.CreateOpenAsync(Client);

        var response = await LifecycleRequests.PostRawAsync(
            Client, SeededCorporations.ApiKeyA, $"{IntakeRequests.Path}/{id}/documents", etag, new string(' ', 70 * 1024) + "{}");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.RequestEntityTooLarge));
    }
}
