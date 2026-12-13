using DamageAssessment.Domain.Corporations;

namespace DamageAssessment.Domain.AssessmentRequests;

public sealed record RoutingDecision(ReviewRoute Route, RoutingReason Reason);

/// <summary>Pure routing rules, applied in order, first match wins (BL-30).</summary>
public static class RoutingPolicy
{
    public static RoutingDecision Decide(
        bool isEmergency,
        decimal estimatedDamageAmount,
        DamageType damageType,
        IReadOnlyCollection<DocumentType> documents,
        RoutingConfiguration configuration)
    {
        if (isEmergency)
        {
            return Expert(RoutingReason.Emergency);
        }

        if (estimatedDamageAmount >= configuration.ExpertReviewThreshold)
        {
            return Expert(RoutingReason.AmountAtOrAboveThreshold);
        }

        if (configuration.AlwaysExpertDamageTypes.Contains(damageType))
        {
            return Expert(RoutingReason.DamageTypeRequiresExpert);
        }

        return MissingDocuments(documents).Count == 0
            ? new RoutingDecision(ReviewRoute.AutomaticReview, RoutingReason.RequiredDocumentsPresent)
            : new RoutingDecision(ReviewRoute.ManualReview, RoutingReason.RequiredDocumentsMissing);
    }

    /// <summary>What is missing from <paramref name="documents"/>: DamagePhoto first, then InvoiceOrCostEstimate (BL-31, BL-53).</summary>
    public static IReadOnlyList<MissingDocument> MissingDocuments(IReadOnlyCollection<DocumentType> documents)
    {
        var missing = new List<MissingDocument>(2);
        if (!documents.Contains(DocumentType.DamagePhoto))
        {
            missing.Add(MissingDocument.DamagePhoto);
        }

        if (!documents.Contains(DocumentType.Invoice) && !documents.Contains(DocumentType.CostEstimate))
        {
            missing.Add(MissingDocument.InvoiceOrCostEstimate);
        }

        return missing;
    }

    private static RoutingDecision Expert(RoutingReason reason) => new(ReviewRoute.ExpertReview, reason);
}
