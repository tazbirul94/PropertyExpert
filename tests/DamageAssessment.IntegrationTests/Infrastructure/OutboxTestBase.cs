using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DamageAssessment.Application.Notifications;
using Microsoft.Extensions.DependencyInjection;

namespace DamageAssessment.IntegrationTests;

/// <summary>
/// Shared set-up for the delivery tests: one API host (worker off, fake clock), a real receiver, corporation A on path "a"
/// and corporation B on path "b". Tests call the dispatcher directly (docs/Plan.md testing strategy).
/// </summary>
public abstract class OutboxTestBase : ApiTestFixtureBase
{
    internal WebhookReceiver Receiver { get; private set; } = null!;

    protected OutboxDispatcher Dispatcher => Factory.Services.GetRequiredService<OutboxDispatcher>();

    protected IOutboxStore Store => Factory.Services.GetRequiredService<IOutboxStore>();

    protected DeliveryPolicy Policy => Factory.Services.GetRequiredService<DeliveryPolicy>();

    [SetUp]
    public async Task StartReceiver()
    {
        Receiver = new WebhookReceiver();
        await Receiver.StartAsync();
        await WebhookTargets.SetAsync(SeededCorporations.A, Receiver.UrlFor("a"));
        await WebhookTargets.SetAsync(SeededCorporations.B, Receiver.UrlFor("b"));
    }

    [TearDown]
    public async Task StopReceiver()
    {
        await Receiver.DisposeAsync();
        await WebhookTargets.RestoreSeedAsync();
    }

    /// <summary>Creates a request through the API (which stores the event in the same transaction) and returns its id.</summary>
    protected async Task<Guid> CreateRequestAsync(string apiKey, string externalOrderId)
    {
        var body = IntakeRequests.Valid();
        body["externalOrderId"] = externalOrderId;
        var response = await IntakeRequests.PostAsync(Client, apiKey, body);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    internal static async Task<OutboxRows.Row> SingleEventAsync(Guid requestId) => (await OutboxRows.ReadAsync(requestId)).Single();

    /// <summary>Moves the fake clock forward (it cannot go back); tests only move it by minutes so intake dates stay valid.</summary>
    protected void Advance(TimeSpan by) => Factory.Clock.Advance(by);
}
