using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace DamageAssessment.IntegrationTests;

/// <summary>Creation stores its notification event in the same transaction, and only when it creates (BL-90, BL-91).</summary>
[TestFixture]
public sealed class OutboxOnIntakeTests : IDisposable
{
    private TestApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        _factory = new TestApiFactory();
        _client = _factory.CreateClient();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown() => Dispose();

    [SetUp]
    public Task SetUp() => PostgresFixture.ResetRequestsAsync();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Test, Property("Rule", "BL-90"), Property("Rule", "BL-91")]
    public async Task Create_StoresOneCreatedEvent_WithSequenceOne()
    {
        var response = await IntakeRequests.PostAsync(_client, SeededCorporations.ApiKeyA, IntakeRequests.Valid());
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var events = await OutboxRows.ReadAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        Assert.That(events, Has.Count.EqualTo(1));
        Assert.That(events[0].RequestId, Is.EqualTo(id));
        Assert.That(events[0].CorporationId, Is.EqualTo(SeededCorporations.A));
        Assert.That(events[0].Type, Is.EqualTo("AssessmentRequestCreated"));
        Assert.That(events[0].Sequence, Is.EqualTo(1));
        Assert.That(events[0].Status, Is.EqualTo("Pending"));
        Assert.That(events[0].FailedAttempts, Is.EqualTo(0));
    }

    [Test, Property("Rule", "BL-90"), Property("Rule", "BL-40")]
    public async Task Replay_And_Conflict_StoreNoSecondEvent()
    {
        await IntakeRequests.PostAsync(_client, SeededCorporations.ApiKeyA, IntakeRequests.Valid());
        var replay = await IntakeRequests.PostAsync(_client, SeededCorporations.ApiKeyA, IntakeRequests.Valid());
        var changed = IntakeRequests.Valid();
        changed["estimatedDamageAmount"] = 99m;
        var conflict = await IntakeRequests.PostAsync(_client, SeededCorporations.ApiKeyA, changed);

        Assert.That(replay.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(conflict.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        Assert.That(await OutboxRows.ReadAsync(), Has.Count.EqualTo(1));
    }

    [Test, Property("Rule", "BL-45"), Property("Rule", "BL-91")]
    public async Task ParallelIdenticalRequests_StoreExactlyOneEvent()
    {
        var calls = Enumerable.Range(0, 20)
            .Select(_ => IntakeRequests.PostAsync(_client, SeededCorporations.ApiKeyA, IntakeRequests.Valid()));
        var responses = await Task.WhenAll(calls);

        Assert.That(responses.Count(r => r.StatusCode == HttpStatusCode.Created), Is.EqualTo(1));
        Assert.That(await OutboxRows.ReadAsync(), Has.Count.EqualTo(1));
    }
}
