using DamageAssessment.Domain.AssessmentRequests;

namespace DamageAssessment.Api.AssessmentRequests.Contracts;

/// <summary>One audit entry on the wire (BL-75, BL-79). <c>Version</c> orders the entries; the time is informational.</summary>
public sealed record HistoryEntryResponse(
    int Version,
    DateTime OccurredAtUtc,
    AuditTrigger Trigger,
    AssessmentStatus? StatusBefore,
    AssessmentStatus StatusAfter,
    ReviewRoute? RouteBefore,
    ReviewRoute RouteAfter)
{
    public static HistoryEntryResponse From(HistoryEntry entry) => new(
        entry.Version, entry.OccurredAtUtc.UtcDateTime, entry.Trigger, entry.StatusBefore, entry.StatusAfter, entry.RouteBefore, entry.RouteAfter);
}
