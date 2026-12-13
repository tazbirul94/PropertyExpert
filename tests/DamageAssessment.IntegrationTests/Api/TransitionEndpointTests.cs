using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace DamageAssessment.IntegrationTests;

/// <summary>POST /api/assessment-requests/{id}/transitions (BL-50..BL-52, BL-65..BL-67).</summary>
[TestFixture]
public sealed class TransitionEndpointTests : ApiTestFixtureBase
{
    [Test, Property("Rule", "BL-51"), Property("Rule", "BL-67"), Property("Rule", "BL-90")]
    public async Task StartThenComplete_MovesThroughTheLifecycle_WithAnEventPerStatusChange()
    {
        var (id, etag) = await LifecycleRequests.CreateOpenAsync(Client);

        var started = await LifecycleRequests.TransitionAsync(Client, SeededCorporations.ApiKeyA, id, etag, "Start");
        var completed = await LifecycleRequests.TransitionAsync(Client, SeededCorporations.ApiKeyA, id, started.Headers.ETag!.Tag, "Complete");

        Assert.That(started.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That((await started.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString(), Is.EqualTo("InReview"));
        Assert.That(started.Headers.ETag?.Tag, Is.EqualTo("\"2\""));
        Assert.That((await completed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString(), Is.EqualTo("Completed"));
        Assert.That(completed.Headers.ETag?.Tag, Is.EqualTo("\"3\""));
        Assert.That((await OutboxRows.ReadAsync(id)).Select(e => (e.Type, e.Sequence)), Is.EqualTo(new[]
        {
            ("AssessmentRequestCreated", 1), ("AssessmentRequestStatusChanged", 2), ("AssessmentRequestStatusChanged", 3),
        }));
    }

    [TestCase(true)]
    [TestCase(false)]
    [Property("Rule", "BL-51"), Property("Rule", "BL-67")]
    public async Task Cancel_IsAllowedFromAwaitingDocumentsAndOpen(bool awaiting)
    {
        var (id, etag) = awaiting
            ? await LifecycleRequests.CreateAwaitingAsync(Client)
            : await LifecycleRequests.CreateOpenAsync(Client);

        var response = await LifecycleRequests.TransitionAsync(Client, SeededCorporations.ApiKeyA, id, etag, "Cancel");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That((await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString(), Is.EqualTo("Cancelled"));
    }

    [Test, Property("Rule", "BL-51")]
    public async Task Cancel_IsAllowedFromInReview()
    {
        var (id, etag) = await LifecycleRequests.CreateOpenAsync(Client);
        etag = (await LifecycleRequests.TransitionAsync(Client, SeededCorporations.ApiKeyA, id, etag, "Start")).Headers.ETag!.Tag;

        var response = await LifecycleRequests.TransitionAsync(Client, SeededCorporations.ApiKeyA, id, etag, "Cancel");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [Test, Property("Rule", "BL-66"), Property("Rule", "BL-87"), Property("Rule", "BL-90")]
    public async Task ForbiddenTransition_Returns409NamingStatusAndAction_AndChangesNothing()
    {
        var (id, etag) = await LifecycleRequests.CreateOpenAsync(Client);

        var response = await LifecycleRequests.TransitionAsync(Client, SeededCorporations.ApiKeyA, id, etag, "Complete");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(problem.GetProperty("code").GetString(), Is.EqualTo("invalid_transition"));
        Assert.That(problem.GetProperty("detail").GetString(), Does.Contain("Open").And.Contain("Complete"));
        Assert.That((await IntakeRequests.GetAsync(Client, SeededCorporations.ApiKeyA, id)).Headers.ETag?.Tag, Is.EqualTo(etag));
        Assert.That(await OutboxRows.ReadAsync(id), Has.Count.EqualTo(1));
    }

    [Test, Property("Rule", "BL-51"), Property("Rule", "BL-66")]
    public async Task StartFromAwaitingDocuments_IsForbidden()
    {
        var (id, etag) = await LifecycleRequests.CreateAwaitingAsync(Client);

        var response = await LifecycleRequests.TransitionAsync(Client, SeededCorporations.ApiKeyA, id, etag, "Start");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
    }

    [TestCase("Start")]
    [TestCase("Complete")]
    [TestCase("Cancel")]
    [Property("Rule", "BL-52"), Property("Rule", "BL-66")]
    public async Task CompletedAndCancelled_AreTerminal(string action)
    {
        var (completedId, completedEtag) = await LifecycleRequests.CreateOpenAsync(Client, orderId: "ORD-T-1");
        completedEtag = (await LifecycleRequests.TransitionAsync(Client, SeededCorporations.ApiKeyA, completedId, completedEtag, "Start")).Headers.ETag!.Tag;
        completedEtag = (await LifecycleRequests.TransitionAsync(Client, SeededCorporations.ApiKeyA, completedId, completedEtag, "Complete")).Headers.ETag!.Tag;
        var (cancelledId, cancelledEtag) = await LifecycleRequests.CreateOpenAsync(Client, orderId: "ORD-T-2");
        cancelledEtag = (await LifecycleRequests.TransitionAsync(Client, SeededCorporations.ApiKeyA, cancelledId, cancelledEtag, "Cancel")).Headers.ETag!.Tag;

        var fromCompleted = await LifecycleRequests.TransitionAsync(Client, SeededCorporations.ApiKeyA, completedId, completedEtag, action);
        var fromCancelled = await LifecycleRequests.TransitionAsync(Client, SeededCorporations.ApiKeyA, cancelledId, cancelledEtag, action);

        Assert.That(fromCompleted.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        Assert.That(fromCancelled.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
    }

    [TestCase("""{"action":"Reopen"}""")]
    [TestCase("""{"action":"start"}""")]
    [TestCase("""{"action":1}""")]
    [TestCase("""{"action":null}""")]
    [TestCase("{}")]
    [Property("Rule", "BL-65")]
    public async Task UnknownOrMissingAction_Returns400(string body)
    {
        var (id, etag) = await LifecycleRequests.CreateOpenAsync(Client);

        var response = await LifecycleRequests.PostRawAsync(Client, SeededCorporations.ApiKeyA, $"{IntakeRequests.Path}/{id}/transitions", etag, body);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(await LifecycleRequests.CodeAsync(response), Is.EqualTo("validation_failed"));
    }

    [Test, Property("Rule", "BL-65"), Property("Rule", "BL-87")]
    public async Task InvalidActionOnATerminalRequest_Returns400_Not409()
    {
        var (id, etag) = await LifecycleRequests.CreateOpenAsync(Client);
        etag = (await LifecycleRequests.TransitionAsync(Client, SeededCorporations.ApiKeyA, id, etag, "Cancel")).Headers.ETag!.Tag;

        var response = await LifecycleRequests.PostRawAsync(Client, SeededCorporations.ApiKeyA, $"{IntakeRequests.Path}/{id}/transitions", etag, """{"action":"Nope"}""");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), "invalid body (400) comes before the status check (409)");
    }
}
