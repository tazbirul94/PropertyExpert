using System.Net;
using DamageAssessment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DamageAssessment.IntegrationTests;

/// <summary>Proves the host boots against the real database and migrates it at startup (Plan decision 11).</summary>
[TestFixture]
public class ApiHostSmokeTests
{
    [Test, Property("Rule", "NFR-05")]
    public async Task UnknownRoute_ReturnsNotFound_WhenHostBoots()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();

        using var request = new HttpRequestMessage(HttpMethod.Get, "/does-not-exist");
        request.Headers.Add("X-Api-Key", SeededCorporations.ApiKeyA);

        var response = await client.SendAsync(request);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test, Property("Rule", "NFR-03")]
    public async Task HostStartup_MigratesTheDatabase_AndUsesTheInjectedClock()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.That(await db.Database.GetPendingMigrationsAsync(), Is.Empty);
        Assert.That(scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow(), Is.EqualTo(TestApiFactory.StartTime));
    }
}
