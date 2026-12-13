namespace DamageAssessment.Application.Notifications;

/// <summary>The stored events as the dispatcher needs them. Every result is written only by the holder of the current lease (BL-100).</summary>
public interface IOutboxStore
{
    /// <summary>Corporations that have an undelivered event which is due and not leased (BL-101: claiming is per corporation).</summary>
    Task<IReadOnlyList<Guid>> FindCorporationsWithDueEventsAsync(DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>
    /// Leases up to <paramref name="max"/> due events of one corporation, skipping rows another worker holds. Leasing is not
    /// an attempt (BL-93a).
    /// </summary>
    Task<IReadOnlyList<OutboxDelivery>> ClaimAsync(Guid corporationId, int max, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Each Record method returns false when the lease was lost to another worker; the result is then discarded.</summary>
    Task<bool> RecordDeliveredAsync(OutboxDelivery delivery, CancellationToken cancellationToken);

    Task<bool> RecordNotApplicableAsync(OutboxDelivery delivery, CancellationToken cancellationToken);

    /// <summary>Counts one failed attempt; schedules the retry or marks the event Failed after the last allowed attempt.</summary>
    Task<bool> RecordFailureAsync(OutboxDelivery delivery, string reason, DateTimeOffset now, CancellationToken cancellationToken);
}
