using DamageAssessment.Domain.AssessmentRequests;
using DamageAssessment.Infrastructure.Corporations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DamageAssessment.Infrastructure.AssessmentRequests;

internal sealed class AssessmentRequestConfiguration : IEntityTypeConfiguration<AssessmentRequest>
{
    public const string ExternalOrderIdIndexName = "ux_assessment_requests_corporation_external_order_id";

    public void Configure(EntityTypeBuilder<AssessmentRequest> builder)
    {
        builder.ToTable("assessment_requests");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();

        builder.Property(r => r.ExternalOrderId).HasMaxLength(64);
        builder.Property(r => r.CountryCode).HasMaxLength(2);
        builder.Property(r => r.Currency).HasMaxLength(3);
        builder.Property(r => r.EstimatedDamageAmount).HasPrecision(18, 2);
        builder.Property(r => r.IncidentDate);
        builder.Property(r => r.IsEmergency);
        builder.Property(r => r.CreatedAtUtc);
        builder.Property(r => r.UpdatedAtUtc);
        builder.Property(r => r.DamageType).HasConversion<string>().HasMaxLength(20);
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(r => r.Route).HasConversion<string>().HasMaxLength(20);
        builder.Property(r => r.RoutingReason).HasConversion<string>().HasMaxLength(40);

        // Optimistic concurrency and the ETag source (BL-70..BL-72): UPDATE ... WHERE version = <loaded version>.
        builder.Property(r => r.Version).IsConcurrencyToken();

        // Original intake data is immutable (BL-42); the current list is separate.
        builder.PrimitiveCollection(r => r.SubmittedDocuments).ElementType().HasConversion<string>();
        builder.Property(r => r.SubmittedDocuments).HasField("_submittedDocuments").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.PrimitiveCollection(r => r.Documents).ElementType().HasConversion<string>();
        builder.Property(r => r.Documents).HasField("_documents").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Ignore(r => r.MissingDocuments);

        // Idempotency (BL-04, BL-40, BL-45): unique per corporation, case-sensitive, enforced by the database.
        builder.HasIndex(r => new { r.CorporationId, r.ExternalOrderId })
            .IsUnique()
            .HasDatabaseName(ExternalOrderIdIndexName);

        // Keyset pagination, newest first (Plan decision 10).
        builder.HasIndex(r => new { r.CorporationId, r.CreatedAtUtc, r.Id })
            .IsDescending(false, true, true)
            .HasDatabaseName("ix_assessment_requests_corporation_created");

        builder.HasOne<CorporationEntity>().WithMany().HasForeignKey(r => r.CorporationId).OnDelete(DeleteBehavior.Restrict);

        // Append-only audit history, keyed and ordered by request version (BL-79).
        builder.OwnsMany(r => r.History, history =>
        {
            history.ToTable("assessment_request_history");
            history.WithOwner().HasForeignKey("RequestId");
            history.HasKey("RequestId", nameof(HistoryEntry.Version));
            history.Property(h => h.Version).ValueGeneratedNever();
            history.Property(h => h.Trigger).HasConversion<string>().HasMaxLength(20);
            history.Property(h => h.StatusBefore).HasConversion<string>().HasMaxLength(20);
            history.Property(h => h.StatusAfter).HasConversion<string>().HasMaxLength(20);
            history.Property(h => h.RouteBefore).HasConversion<string>().HasMaxLength(20);
            history.Property(h => h.RouteAfter).HasConversion<string>().HasMaxLength(20);
            history.Ignore(h => h.StatusChanged);
        });
        builder.Navigation(r => r.History).HasField("_history").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
