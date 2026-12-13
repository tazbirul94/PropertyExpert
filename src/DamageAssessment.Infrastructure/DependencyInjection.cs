using DamageAssessment.Application.AssessmentRequests;
using DamageAssessment.Application.Common;
using DamageAssessment.Application.Corporations;
using DamageAssessment.Application.Notifications;
using DamageAssessment.Infrastructure.AssessmentRequests;
using DamageAssessment.Infrastructure.Corporations;
using DamageAssessment.Infrastructure.Notifications;
using DamageAssessment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DamageAssessment.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Registers Infrastructure services (persistence, outbox store and webhook sender; the worker that runs the dispatcher is hosted by the Api).</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString, DeliveryPolicy? deliveryPolicy = null)
    {
        deliveryPolicy ??= new DeliveryPolicy();
        deliveryPolicy.Validate(); // a bad combination of settings stops the start, not the first delivery
        services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<IAssessmentRequestRepository, AssessmentRequestRepository>();
        services.AddScoped<ICorporationDirectory, CorporationDirectory>();
        services.AddScoped<IDatabaseProbe, DatabaseProbe>();
        services.AddSingleton(deliveryPolicy);
        services.AddSingleton<IOutboxStore, OutboxStore>();
        services.AddSingleton<IWebhookSender, HttpWebhookSender>();
        services.AddSingleton<OutboxDispatcher>();
        return services;
    }
}
