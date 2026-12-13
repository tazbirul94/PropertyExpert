using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace DamageAssessment.IntegrationTests;

/// <summary>Two callers changing the same version never both succeed (BL-71, T-08), decided by the database.</summary>
[TestFixture]
public sealed class ConcurrentChangeTests : ApiTestFixtureBase
{
    private static async Task<HttpResponseMessage[]> RunTogetherAsync(IEnumerable<Func<Task<HttpResponseMessage>>> calls)
    {
        var barrier = new TaskCompletionSource();
        var tasks = calls.Select(async call =>
        {
            await barrier.Task;
            return await call();
        }).ToArray();
        barrier.SetResult();
        return await Task.WhenAll(tasks);
    }

    [Test, Property("Rule", "BL-71"), Property("Rule", "BL-91"), Property("Rule", "BL-90")]
    public async Task ParallelIdenticalTransitions_OneSucceeds_OthersGet412_AndOneEventExists()
    {
        var (id, etag) = await LifecycleRequests.CreateOpenAsync(Client);

        var responses = await RunTogetherAsync(Enumerable.Range(0, 12).Select(_ =>
            (Func<Task<HttpResponseMessage>>)(() => LifecycleRequests.TransitionAsync(Client, SeededCorporations.ApiKeyA, id, etag, "Start"))));

        Assert.That(responses.Count(r => r.StatusCode == HttpStatusCode.OK), Is.EqualTo(1));
        Assert.That(responses.Count(r => r.StatusCode == HttpStatusCode.PreconditionFailed), Is.EqualTo(11));
        var events = await OutboxRows.ReadAsync(id);
        Assert.That(events.Select(e => e.Sequence), Is.EqualTo(new[] { 1, 2 }), "creation plus exactly one status change");
        Assert.That((await IntakeRequests.GetAsync(Client, SeededCorporations.ApiKeyA, id)).Headers.ETag?.Tag, Is.EqualTo("\"2\""));
    }

    [Test, Property("Rule", "BL-71")]
    public async Task ParallelStartAndCancel_ExactlyOneWins()
    {
        var (id, etag) = await LifecycleRequests.CreateOpenAsync(Client);

        var responses = await RunTogetherAsync(
        [
            () => LifecycleRequests.TransitionAsync(Client, SeededCorporations.ApiKeyA, id, etag, "Start"),
            () => LifecycleRequests.TransitionAsync(Client, SeededCorporations.ApiKeyA, id, etag, "Cancel"),
        ]);

        Assert.That(responses.Count(r => r.StatusCode == HttpStatusCode.OK), Is.EqualTo(1));
        Assert.That(responses.Count(r => r.StatusCode == HttpStatusCode.PreconditionFailed), Is.EqualTo(1));
        Assert.That(await OutboxRows.ReadAsync(id), Has.Count.EqualTo(2));
    }

    [Test, Property("Rule", "BL-71"), Property("Rule", "BL-79")]
    public async Task ParallelDocumentAdditions_OneSucceeds_AndHistoryHasNoGap()
    {
        var (id, etag) = await LifecycleRequests.CreateOpenAsync(Client);

        var responses = await RunTogetherAsync(Enumerable.Range(0, 8).Select(_ =>
            (Func<Task<HttpResponseMessage>>)(() => LifecycleRequests.AddDocumentsAsync(Client, SeededCorporations.ApiKeyA, id, etag, "Invoice"))));

        Assert.That(responses.Count(r => r.StatusCode == HttpStatusCode.OK), Is.EqualTo(1));
        Assert.That(responses.Count(r => r.StatusCode == HttpStatusCode.PreconditionFailed), Is.EqualTo(7));
        var history = await LifecycleRequests.HistoryAsync(Client, SeededCorporations.ApiKeyA, id);
        var versions = (await history.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("items").EnumerateArray().Select(e => e.GetProperty("version").GetInt32());
        Assert.That(versions, Is.EqualTo(new[] { 1, 2 }));
    }
}
