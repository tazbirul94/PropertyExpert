namespace DamageAssessment.IntegrationTests;

/// <summary>One in-process API per test class and a clean request/outbox state per test.</summary>
public abstract class ApiTestFixtureBase : IDisposable
{
    protected TestApiFactory Factory { get; private set; } = null!;

    protected HttpClient Client { get; private set; } = null!;

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        Factory = new TestApiFactory();
        Client = Factory.CreateClient();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown() => Dispose();

    [SetUp]
    public Task SetUp() => PostgresFixture.ResetRequestsAsync();

    public void Dispose()
    {
        Client?.Dispose();
        Factory?.Dispose();
        GC.SuppressFinalize(this);
    }
}
