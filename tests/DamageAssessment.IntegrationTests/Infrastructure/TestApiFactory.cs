using DamageAssessment.Application.Notifications;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;

namespace DamageAssessment.IntegrationTests;

/// <summary>The API in-process against the shared PostgreSQL container, with a controllable clock (NFR-06).</summary>
public sealed class TestApiFactory : WebApplicationFactory<Program>
{
    public static readonly DateTimeOffset StartTime = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    public FakeTimeProvider Clock { get; } = new(StartTime);

    /// <summary>Delivery settings of this host. The timeout is short so a timeout test is quick; the rest are the approved defaults.</summary>
    public DeliveryPolicy Policy { get; init; } = new() { AttemptTimeout = TimeSpan.FromSeconds(2) };

    public CapturingLoggerProvider Logs { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:DamageAssessment", PostgresFixture.ConnectionString);
        // Tests call the dispatcher themselves with the fake clock; only the worker smoke test turns the worker on.
        builder.UseSetting("Outbox:WorkerEnabled", "false");
        builder.ConfigureLogging(logging => logging.AddProvider(Logs));
        builder.ConfigureServices(services =>
        {
            services.Replace(ServiceDescriptor.Singleton<TimeProvider>(Clock));
            services.Replace(ServiceDescriptor.Singleton(Policy));
            services.AddControllers().AddApplicationPart(typeof(ProbeController).Assembly);
        });
    }
}
