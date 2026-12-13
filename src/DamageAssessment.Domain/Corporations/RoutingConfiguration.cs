using DamageAssessment.Domain.AssessmentRequests;

namespace DamageAssessment.Domain.Corporations;

/// <summary>
/// Routing configuration of one corporation in one country, already resolved from the database (BL-10..BL-16).
/// </summary>
public sealed record RoutingConfiguration(decimal ExpertReviewThreshold, IReadOnlySet<DamageType> AlwaysExpertDamageTypes)
{
    /// <summary>The corporation's override replaces the country default when present (BL-12).</summary>
    public static RoutingConfiguration For(decimal defaultThreshold, decimal? overrideThreshold, IEnumerable<DamageType> alwaysExpertDamageTypes) =>
        new(overrideThreshold ?? defaultThreshold, alwaysExpertDamageTypes.ToHashSet());
}
