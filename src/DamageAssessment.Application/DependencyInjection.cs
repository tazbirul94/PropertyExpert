using DamageAssessment.Application.AssessmentRequests;
using Microsoft.Extensions.DependencyInjection;

namespace DamageAssessment.Application;

public static class DependencyInjection
{
    /// <summary>Registers the use-case handlers (one small class each, no mediator).</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<CreateAssessmentRequestHandler>();
        services.AddScoped<GetAssessmentRequestHandler>();
        services.AddScoped<AddDocumentsHandler>();
        services.AddScoped<TransitionHandler>();
        services.AddScoped<GetHistoryHandler>();
        return services;
    }
}
