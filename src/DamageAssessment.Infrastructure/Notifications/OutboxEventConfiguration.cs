using DamageAssessment.Domain.AssessmentRequests;
using DamageAssessment.Infrastructure.Corporations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DamageAssessment.Infrastructure.Notifications;

internal sealed class OutboxEventConfiguration : IEntityTypeConfiguration<OutboxEventEntity>
{
    public const string SequenceIndexName = "ux_outbox_events_request_sequence";

    public void Configure(EntityTypeBuilder<OutboxEventEntity> builder)
    {
        builder.ToTable("outbox_events");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.Type).HasMaxLength(40);
        builder.Property(e => e.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(e => e.LastError).HasMaxLength(500);

        // One event per request version: a retried or duplicated write can never store a second event for the same change.
        builder.HasIndex(e => new { e.RequestId, e.Sequence }).IsUnique().HasDatabaseName(SequenceIndexName);

        // What Phase 7 scans: due, undelivered events per corporation.
        builder.HasIndex(e => new { e.CorporationId, e.Status, e.NextAttemptAtUtc }).HasDatabaseName("ix_outbox_events_due");

        builder.HasOne<AssessmentRequest>().WithMany().HasForeignKey(e => e.RequestId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<CorporationEntity>().WithMany().HasForeignKey(e => e.CorporationId).OnDelete(DeleteBehavior.Restrict);
    }
}
