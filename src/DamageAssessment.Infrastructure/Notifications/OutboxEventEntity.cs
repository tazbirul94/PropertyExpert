namespace DamageAssessment.Infrastructure.Notifications;

/// <summary>
/// A notification stored in the same transaction as the change that caused it (BL-90, BL-91). All delivery columns of
/// Plan decision 9 exist from the start so Phase 7 needs no schema change; this phase writes only the first six.
/// </summary>
internal sealed class OutboxEventEntity
{
    public Guid Id { get; init; }

    public Guid RequestId { get; init; }

    public Guid CorporationId { get; init; }

    public string Type { get; init; } = string.Empty;

    public DateTimeOffset OccurredAtUtc { get; init; }

    /// <summary>The request version after the change; receivers order events with it (BL-98).</summary>
    public int Sequence { get; init; }

    public OutboxStatus Status { get; set; }

    public int FailedAttempts { get; set; }

    public DateTimeOffset NextAttemptAtUtc { get; set; }

    public Guid? LeaseToken { get; set; }

    public DateTimeOffset? LeaseUntilUtc { get; set; }

    /// <summary>Diagnostic only: how often the event was claimed (BL-93a).</summary>
    public int ClaimCount { get; set; }

    public string? LastError { get; set; }
}
