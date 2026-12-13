using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DamageAssessment.IntegrationTests;

/// <summary>Proves the test host can boot the Api in-process. Real endpoint tests start in Phase 3/4 with a database.</summary>
[TestFixture]
public class ApiHostSmokeTests
{
    [Test, Property("Rule", "NFR-05")]
    public async Task UnknownRoute_ReturnsNotFound_WhenHostBoots()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/does-not-exist");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }
}
