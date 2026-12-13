namespace DamageAssessment.Infrastructure.Notifications;

/// <summary>The JSON body of a webhook call (BL-92, BL-98). <c>EventId</c> lets receivers ignore duplicates; <c>Sequence</c> orders events of one request.</summary>
internal sealed record WebhookPayload(Guid EventId, Guid RequestId, string Type, DateTimeOffset OccurredAtUtc, int Sequence);
