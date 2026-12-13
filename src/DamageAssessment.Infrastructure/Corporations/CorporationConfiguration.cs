using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DamageAssessment.Infrastructure.Corporations;

internal sealed class CorporationConfiguration : IEntityTypeConfiguration<CorporationEntity>
{
    public void Configure(EntityTypeBuilder<CorporationEntity> builder)
    {
        builder.ToTable("corporations");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Name).HasMaxLength(100);
        builder.Property(c => c.ApiKeyHash).HasMaxLength(64);
        builder.Property(c => c.WebhookUrl).HasMaxLength(500);
        builder.HasIndex(c => c.ApiKeyHash).IsUnique().HasDatabaseName("ux_corporations_api_key_hash");
    }
}
