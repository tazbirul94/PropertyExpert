using DamageAssessment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DamageAssessment.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Registers Infrastructure services (persistence now, outbox worker in Phase 7).</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));
        return services;
    }
}
