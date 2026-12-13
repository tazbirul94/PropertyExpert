namespace DamageAssessment.Application.Notifications;

/// <summary>One claimed event, ready to be sent. The lease token proves which worker may record its result (BL-100).</summary>
/// <param name="FailedAttempts">Failed attempts before this one (BL-93a); only used to number the attempt in logs and to tell a retry from the last try.</param>
/// <param name="LeaseRecovered">True when an earlier lease on this event expired without a result (a crashed or stalled worker, BL-95).</param>
/// <param name="WebhookUrl">Read from the corporation when the event is claimed; null means nothing to deliver (BL-94, BL-101).</param>
public sealed record OutboxDelivery(
    Guid EventId,
    Guid RequestId,
    Guid CorporationId,
    string Type,
    DateTimeOffset OccurredAtUtc,
    int Sequence,
    Guid LeaseToken,
    int FailedAttempts,
    bool LeaseRecovered,
    string? WebhookUrl);
