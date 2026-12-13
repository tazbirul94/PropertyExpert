namespace DamageAssessment.Domain.AssessmentRequests;

/// <summary>
/// One append-only audit entry (BL-75..BL-79). Ordered by <see cref="Version"/>, the request version after the change;
/// the time is informational only.
/// </summary>
public sealed record HistoryEntry(
    int Version,
    DateTimeOffset OccurredAtUtc,
    AuditTrigger Trigger,
    AssessmentStatus? StatusBefore,
    AssessmentStatus StatusAfter,
    ReviewRoute? RouteBefore,
    ReviewRoute RouteAfter)
{
    /// <summary>True for creation and every status change: these produce a notification event (BL-90).</summary>
    public bool StatusChanged => StatusBefore != StatusAfter;
}
