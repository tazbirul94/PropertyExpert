using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DamageAssessment.Infrastructure.Corporations;

internal sealed class CorporationCountryConfiguration : IEntityTypeConfiguration<CorporationCountryEntity>
{
    public void Configure(EntityTypeBuilder<CorporationCountryEntity> builder)
    {
        builder.ToTable("corporation_countries");
        builder.HasKey(c => new { c.CorporationId, c.CountryCode });
        builder.Property(c => c.CountryCode).HasMaxLength(2);
        builder.Property(c => c.ExpertThresholdOverride).HasPrecision(18, 2);
        builder.HasOne<CorporationEntity>().WithMany().HasForeignKey(c => c.CorporationId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<CountryEntity>().WithMany().HasForeignKey(c => c.CountryCode).OnDelete(DeleteBehavior.Restrict);
    }
}
