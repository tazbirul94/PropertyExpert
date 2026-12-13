using Microsoft.Extensions.DependencyInjection;

namespace DamageAssessment.Application;

public static class DependencyInjection
{
    /// <summary>Registers Application services (handlers are added phase by phase).</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services) => services;
}
