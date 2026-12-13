using Microsoft.Extensions.DependencyInjection;

namespace DamageAssessment.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Registers Infrastructure services (persistence in Phase 2, outbox worker in Phase 7).</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services) => services;
}
