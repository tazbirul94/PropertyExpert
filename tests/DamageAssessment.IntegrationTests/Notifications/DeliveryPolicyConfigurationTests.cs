using DamageAssessment.Application.Notifications;
using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.Hosting;

namespace DamageAssessment.IntegrationTests;

/// <summary>The "Outbox" configuration section replaces the defaults (it must not append to them) and bad values stop the start (BL-98).</summary>
[TestFixture]
public sealed class DeliveryPolicyConfigurationTests
{
    private static DeliveryPolicy? Bind(Dictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build().GetSection("Outbox").Get<DeliveryPolicy>();

    [Test, Property("Rule", "BL-98")]
    public void Section_ReplacesTheBackoffAndTheOtherSettings()
    {
        var policy = Bind(new()
        {
            ["Outbox:Backoff:0"] = "00:00:01",
            ["Outbox:Backoff:1"] = "00:00:02",
            ["Outbox:MaxFailedAttempts"] = "3",
            ["Outbox:AttemptTimeout"] = "00:00:07",
        })!;

        Assert.That(policy.Backoff, Is.EqualTo(new[] { TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2) }));
        Assert.That(policy.MaxFailedAttempts, Is.EqualTo(3));
        Assert.That(policy.AttemptTimeout, Is.EqualTo(TimeSpan.FromSeconds(7)));
        Assert.That(policy.LeaseDuration, Is.EqualTo(TimeSpan.FromSeconds(30)));
    }

    [Test, Property("Rule", "BL-98")]
    public void Section_WithAnInvalidValue_FailsAtStartInsteadOfOnTheFirstDelivery() =>
        Assert.That(() => Bind(new() { ["Outbox:PollInterval"] = "00:00:00" }), Throws.Exception);

    [Test, Property("Rule", "BL-100")]
    public async Task Host_WithALeaseTooShortForTheAttemptTimeout_FailsAtStart()
    {
        await using var factory = new TestApiFactory().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Outbox:AttemptTimeout", "00:00:20");
            builder.UseSetting("Outbox:LeaseDuration", "00:00:22");
        });

        var error = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());
        Assert.That(error!.Message, Does.Contain("LeaseDuration"));
    }

    [Test, Property("Rule", "BL-100")]
    public async Task Host_WithALongerTimeoutAndAMatchingLease_Starts()
    {
        await using var factory = new TestApiFactory().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Outbox:AttemptTimeout", "00:00:20");
            builder.UseSetting("Outbox:LeaseDuration", "00:01:00");
        });

        using var client = factory.CreateClient();

        Assert.That((await client.GetAsync("/health")).IsSuccessStatusCode, Is.True);
    }
}
