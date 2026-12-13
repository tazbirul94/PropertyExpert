using System.Net;
using DamageAssessment.Application.Common;
using Microsoft.Extensions.DependencyInjection;

namespace DamageAssessment.IntegrationTests;

[TestFixture]
public class HealthTests
{
    [Test, Property("Rule", "BL-06"), Property("Rule", "FR-21")]
    public async Task Health_IsAnonymous_AndHealthyWithTheDatabase()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await response.Content.ReadAsStringAsync(), Is.EqualTo("Healthy"));
    }

    [Test, Property("Rule", "FR-21")]
    public async Task Health_Returns503_WhenTheDatabaseCannotBeReached()
    {
        await using var factory = new TestApiFactory().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.AddScoped<IDatabaseProbe, UnreachableDatabaseProbe>()));
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.ServiceUnavailable));
    }

    private sealed class UnreachableDatabaseProbe : IDatabaseProbe
    {
        public Task<bool> CanConnectAsync(CancellationToken cancellationToken) => Task.FromResult(false);
    }
}
