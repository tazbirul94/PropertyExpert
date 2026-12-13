using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DamageAssessment.Infrastructure.Corporations;

internal sealed class CorporationExpertDamageTypeConfiguration : IEntityTypeConfiguration<CorporationExpertDamageTypeEntity>
{
    public void Configure(EntityTypeBuilder<CorporationExpertDamageTypeEntity> builder)
    {
        builder.ToTable("corporation_expert_damage_types");
        builder.HasKey(c => new { c.CorporationId, c.DamageType });
        builder.Property(c => c.DamageType).HasMaxLength(20);
        builder.HasOne<CorporationEntity>().WithMany().HasForeignKey(c => c.CorporationId).OnDelete(DeleteBehavior.Cascade);
    }
}
