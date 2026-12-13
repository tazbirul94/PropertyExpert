namespace DamageAssessment.Infrastructure.Notifications;

/// <summary>Event type names sent to webhooks (BL-98). Part of the public contract: never rename.</summary>
internal static class OutboxEventTypes
{
    public const string Created = "AssessmentRequestCreated";
    public const string StatusChanged = "AssessmentRequestStatusChanged";
}
