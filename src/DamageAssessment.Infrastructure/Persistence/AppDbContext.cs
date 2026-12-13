using DamageAssessment.Domain.AssessmentRequests;
using DamageAssessment.Infrastructure.Corporations;
using DamageAssessment.Infrastructure.Notifications;
using Microsoft.EntityFrameworkCore;

namespace DamageAssessment.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<AssessmentRequest> AssessmentRequests => Set<AssessmentRequest>();

    public DbSet<CorporationEntity> Corporations => Set<CorporationEntity>();

    public DbSet<CountryEntity> Countries => Set<CountryEntity>();

    public DbSet<CorporationCountryEntity> CorporationCountries => Set<CorporationCountryEntity>();

    public DbSet<CorporationExpertDamageTypeEntity> CorporationExpertDamageTypes => Set<CorporationExpertDamageTypeEntity>();

    internal DbSet<OutboxEventEntity> OutboxEvents => Set<OutboxEventEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // PostgreSQL convention: snake_case columns (ExpertThresholdOverride -> expert_threshold_override).
        foreach (var property in modelBuilder.Model.GetEntityTypes().SelectMany(e => e.GetProperties()))
        {
            property.SetColumnName(ToSnakeCase(property.Name));
        }
    }

    private static string ToSnakeCase(string name) =>
        string.Concat(name.Select((c, i) => i > 0 && char.IsUpper(c) ? "_" + char.ToLowerInvariant(c) : char.ToLowerInvariant(c).ToString()));
}
