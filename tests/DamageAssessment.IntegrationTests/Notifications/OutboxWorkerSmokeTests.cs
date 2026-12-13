using DamageAssessment.Application.Notifications;

namespace DamageAssessment.IntegrationTests;

/// <summary>The hosted worker runs the dispatcher on its own; the details are covered by calling the dispatcher directly.</summary>
[TestFixture]
public sealed class OutboxWorkerSmokeTests
{
    [SetUp]
    public Task SetUp() => PostgresFixture.ResetRequestsAsync();

    [TearDown]
    public Task TearDown() => WebhookTargets.RestoreSeedAsync();

    [Test, Property("Rule", "BL-92"), Property("Rule", "BL-95"), Property("Rule", "BL-99")]
    public async Task Worker_DeliversAStoredEvent_WithoutAnyoneCallingTheDispatcher()
    {
        await using var receiver = new WebhookReceiver();
        await receiver.StartAsync();
        await WebhookTargets.SetAsync(SeededCorporations.A, receiver.UrlFor("a"));
        using var baseFactory = new TestApiFactory { Policy = new DeliveryPolicy { PollInterval = TimeSpan.FromSeconds(1) } };
        using var factory = baseFactory.WithWebHostBuilder(builder => builder.UseSetting("Outbox:WorkerEnabled", "true"));
        using var client = factory.CreateClient();
        var body = IntakeRequests.Valid();
        var response = await IntakeRequests.PostAsync(client, SeededCorporations.ApiKeyA, body);
        Assert.That(response.StatusCode, Is.EqualTo(System.Net.HttpStatusCode.Created));

        // The worker's timer follows the fake clock, so the test moves it; real time only bounds the wait.
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        while (receiver.Hits.Count == 0)
        {
            baseFactory.Clock.Advance(TimeSpan.FromSeconds(1));
            await Task.Delay(20, timeout.Token);
        }

        Assert.That(receiver.Hits.Single().Type, Is.EqualTo("AssessmentRequestCreated"));
    }
}
