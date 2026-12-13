using DamageAssessment.Application.Notifications;

namespace DamageAssessment.Infrastructure.Notifications;

/// <summary>
/// A notification stored in the same transaction as the change that caused it (BL-90, BL-91). Its delivery state changes
/// only through the methods below, and every result needs the current lease token (BL-100): a worker that lost its lease
/// cannot overwrite what the new holder records.
/// </summary>
internal sealed class OutboxEventEntity
{
    private const int MaxErrorLength = 500;

    private OutboxEventEntity()
    {
    }

    public Guid Id { get; private set; }

    public Guid RequestId { get; private set; }

    public Guid CorporationId { get; private set; }

    public string Type { get; private set; } = string.Empty;

    public DateTimeOffset OccurredAtUtc { get; private set; }

    /// <summary>The request version after the change; receivers order events with it (BL-98).</summary>
    public int Sequence { get; private set; }

    public OutboxStatus Status { get; private set; }

    /// <summary>Only deliveries that ended in failure count (BL-93a).</summary>
    public int FailedAttempts { get; private set; }

    public DateTimeOffset NextAttemptAtUtc { get; private set; }

    public Guid? LeaseToken { get; private set; }

    public DateTimeOffset? LeaseUntilUtc { get; private set; }

    /// <summary>Diagnostic only: how often the event was claimed. A claim is not an attempt (BL-93a).</summary>
    public int ClaimCount { get; private set; }

    public string? LastError { get; private set; }

    public static OutboxEventEntity Create(Guid id, Guid requestId, Guid corporationId, string type, DateTimeOffset occurredAtUtc, int sequence) => new()
    {
        Id = id,
        RequestId = requestId,
        CorporationId = corporationId,
        Type = type,
        OccurredAtUtc = occurredAtUtc,
        Sequence = sequence,
        Status = OutboxStatus.Pending,
        NextAttemptAtUtc = occurredAtUtc,
    };

    /// <summary>Takes a fresh lease. Only a pending event whose previous lease (if any) has expired may be claimed.</summary>
    public Guid Claim(DateTimeOffset now, TimeSpan leaseDuration)
    {
        if (Status != OutboxStatus.Pending || NextAttemptAtUtc > now || LeaseUntilUtc >= now)
        {
            throw new InvalidOperationException("The event is not due or is still leased.");
        }

        LeaseToken = Guid.NewGuid();
        LeaseUntilUtc = now + leaseDuration;
        ClaimCount++;
        return LeaseToken.Value;
    }

    public bool RecordDelivered(Guid leaseToken)
    {
        if (!HoldsLease(leaseToken))
        {
            return false;
        }

        Status = OutboxStatus.Delivered;
        LastError = null;
        ReleaseLease();
        return true;
    }

    public bool RecordNotApplicable(Guid leaseToken)
    {
        if (!HoldsLease(leaseToken))
        {
            return false;
        }

        Status = OutboxStatus.NotApplicable;
        ReleaseLease();
        return true;
    }

    public bool RecordFailure(Guid leaseToken, string error, DateTimeOffset now, DeliveryPolicy policy)
    {
        if (!HoldsLease(leaseToken))
        {
            return false;
        }

        FailedAttempts++;
        LastError = error.Length <= MaxErrorLength ? error : error[..MaxErrorLength];
        var delay = policy.DelayAfterFailure(FailedAttempts);
        if (delay is null)
        {
            Status = OutboxStatus.Failed;
        }
        else
        {
            NextAttemptAtUtc = now + delay.Value;
        }

        ReleaseLease();
        return true;
    }

    private bool HoldsLease(Guid leaseToken) => Status == OutboxStatus.Pending && LeaseToken == leaseToken;

    private void ReleaseLease()
    {
        LeaseToken = null;
        LeaseUntilUtc = null;
    }
}
