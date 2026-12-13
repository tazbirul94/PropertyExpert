using DamageAssessment.Domain.AssessmentRequests;
using DamageAssessment.Domain.Corporations;

namespace DamageAssessment.UnitTests.AssessmentRequests;

[TestFixture]
public class RoutingPolicyTests
{
    private static readonly DocumentType[] PhotoAndInvoice = [DocumentType.DamagePhoto, DocumentType.Invoice];

    // Corporation A in DE: default threshold 10 000, always-expert Fire.
    private static RoutingConfiguration CorporationA => RoutingConfiguration.For(10_000m, null, [DamageType.Fire]);

    // Corporation B in DE: override 5 000, always-expert Fire and Storm.
    private static RoutingConfiguration CorporationB => RoutingConfiguration.For(10_000m, 5_000m, [DamageType.Fire, DamageType.Storm]);

    private static RoutingDecision Decide(
        RoutingConfiguration configuration,
        bool isEmergency = false,
        decimal amount = 100m,
        DamageType damageType = DamageType.Water,
        params DocumentType[] documents) =>
        RoutingPolicy.Decide(isEmergency, amount, damageType, documents, configuration);

    [Test, Property("Rule", "BL-30"), Property("Rule", "BL-32"), Property("Rule", "BL-33")]
    public void Emergency_RoutesToExpertReview_EvenWithAllDocumentsAndSmallAmount()
    {
        var decision = Decide(CorporationA, isEmergency: true, documents: PhotoAndInvoice);

        Assert.That(decision.Route, Is.EqualTo(ReviewRoute.ExpertReview));
        Assert.That(decision.Reason, Is.EqualTo(RoutingReason.Emergency));
    }

    [Test, Property("Rule", "BL-30")]
    public void Emergency_WinsOverAmountAndDamageType_FirstMatchWins()
    {
        var decision = Decide(CorporationA, isEmergency: true, amount: 50_000m, damageType: DamageType.Fire);

        Assert.That(decision.Reason, Is.EqualTo(RoutingReason.Emergency));
    }

    [TestCase("9999.99", ReviewRoute.AutomaticReview, RoutingReason.RequiredDocumentsPresent)]
    [TestCase("10000.00", ReviewRoute.ExpertReview, RoutingReason.AmountAtOrAboveThreshold)]
    [TestCase("10000.01", ReviewRoute.ExpertReview, RoutingReason.AmountAtOrAboveThreshold)]
    [Property("Rule", "BL-30"), Property("Rule", "BL-33")]
    public void Amount_IsComparedWithGreaterThanOrEqual_AgainstTheThreshold(string amount, ReviewRoute route, RoutingReason reason)
    {
        var decision = Decide(CorporationA, amount: decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture), documents: PhotoAndInvoice);

        Assert.That(decision.Route, Is.EqualTo(route));
        Assert.That(decision.Reason, Is.EqualTo(reason));
    }

    [Test, Property("Rule", "BL-12"), Property("Rule", "BL-30")]
    public void CorporationOverride_ReplacesTheDefaultThreshold()
    {
        // 6 000 is below the default (10 000) but above corporation B's override (5 000).
        var withOverride = Decide(CorporationB, amount: 6_000m, documents: PhotoAndInvoice);
        var withoutOverride = Decide(CorporationA, amount: 6_000m, documents: PhotoAndInvoice);

        Assert.That(withOverride.Reason, Is.EqualTo(RoutingReason.AmountAtOrAboveThreshold));
        Assert.That(withoutOverride.Route, Is.EqualTo(ReviewRoute.AutomaticReview));
    }

    [Test, Property("Rule", "BL-12")]
    public void Threshold_UsesTheDefault_WhenThereIsNoOverride()
    {
        Assert.That(RoutingConfiguration.For(12_000m, null, []).ExpertReviewThreshold, Is.EqualTo(12_000m));
        Assert.That(RoutingConfiguration.For(12_000m, 7_500m, []).ExpertReviewThreshold, Is.EqualTo(7_500m));
    }

    [Test, Property("Rule", "BL-13"), Property("Rule", "BL-30"), Property("Rule", "BL-33")]
    public void AlwaysExpertDamageType_RoutesToExpertReview_AndDependsOnTheCorporation()
    {
        var fireForA = Decide(CorporationA, damageType: DamageType.Fire, documents: PhotoAndInvoice);
        var stormForA = Decide(CorporationA, damageType: DamageType.Storm, documents: PhotoAndInvoice);
        var stormForB = Decide(CorporationB, damageType: DamageType.Storm, documents: PhotoAndInvoice);

        Assert.That(fireForA.Reason, Is.EqualTo(RoutingReason.DamageTypeRequiresExpert));
        Assert.That(stormForA.Route, Is.EqualTo(ReviewRoute.AutomaticReview));
        Assert.That(stormForB.Route, Is.EqualTo(ReviewRoute.ExpertReview));
    }

    [Test, Property("Rule", "BL-30"), Property("Rule", "BL-33")]
    public void AmountRule_WinsOverDamageTypeRule()
    {
        var decision = Decide(CorporationA, amount: 20_000m, damageType: DamageType.Fire);

        Assert.That(decision.Reason, Is.EqualTo(RoutingReason.AmountAtOrAboveThreshold));
    }

    [TestCase(DocumentType.Invoice)]
    [TestCase(DocumentType.CostEstimate)]
    [Property("Rule", "BL-30"), Property("Rule", "BL-33")]
    public void PhotoWithInvoiceOrCostEstimate_RoutesToAutomaticReview(DocumentType financialDocument)
    {
        var decision = Decide(CorporationA, documents: [DocumentType.DamagePhoto, financialDocument]);

        Assert.That(decision.Route, Is.EqualTo(ReviewRoute.AutomaticReview));
        Assert.That(decision.Reason, Is.EqualTo(RoutingReason.RequiredDocumentsPresent));
        Assert.That(RoutingPolicy.MissingDocuments([DocumentType.DamagePhoto, financialDocument]), Is.Empty);
    }

    [Test, Property("Rule", "BL-30"), Property("Rule", "BL-31"), Property("Rule", "BL-33"), Property("Rule", "BL-34")]
    public void MissingDocuments_AreListedPhotoFirst_WhenBothAreMissing()
    {
        var decision = Decide(CorporationA, documents: [DocumentType.Other]);

        Assert.That(decision.Route, Is.EqualTo(ReviewRoute.ManualReview));
        Assert.That(decision.Reason, Is.EqualTo(RoutingReason.RequiredDocumentsMissing));
        Assert.That(RoutingPolicy.MissingDocuments([DocumentType.Other]), Is.EqualTo(new[] { MissingDocument.DamagePhoto, MissingDocument.InvoiceOrCostEstimate }));
    }

    [Test, Property("Rule", "BL-31")]
    public void MissingDocuments_ListsOnlyThePhoto_WhenOnlyThePhotoIsMissing()
    {
        var decision = Decide(CorporationA, documents: [DocumentType.CostEstimate]);

        Assert.That(decision.Route, Is.EqualTo(ReviewRoute.ManualReview));
        Assert.That(RoutingPolicy.MissingDocuments([DocumentType.CostEstimate]), Is.EqualTo(new[] { MissingDocument.DamagePhoto }));
    }

    [Test, Property("Rule", "BL-31")]
    public void MissingDocuments_ListsOnlyInvoiceOrCostEstimate_WhenOnlyThatIsMissing()
    {
        var decision = Decide(CorporationA, documents: [DocumentType.DamagePhoto, DocumentType.Other]);

        Assert.That(decision.Route, Is.EqualTo(ReviewRoute.ManualReview));
        Assert.That(RoutingPolicy.MissingDocuments([DocumentType.DamagePhoto, DocumentType.Other]), Is.EqualTo(new[] { MissingDocument.InvoiceOrCostEstimate }));
    }

    [Test, Property("Rule", "BL-53")]
    public void MissingDocuments_IgnoreOrderAndDuplicates()
    {
        var missing = RoutingPolicy.MissingDocuments([DocumentType.Invoice, DocumentType.Invoice, DocumentType.Other]);

        Assert.That(missing, Is.EqualTo(new[] { MissingDocument.DamagePhoto }));
    }

    [Test, Property("Rule", "BL-34")]
    public void MissingDocument_ValuesAreExactlyTheDocumentedOnes()
    {
        Assert.That(Enum.GetNames<MissingDocument>(), Is.EqualTo(new[] { "DamagePhoto", "InvoiceOrCostEstimate" }));
    }

    [Test, Property("Rule", "BL-33")]
    public void RoutingReason_ValuesAreTheDefinedOnes()
    {
        Assert.That(Enum.GetNames<RoutingReason>(), Is.EquivalentTo(new[]
        {
            "Emergency", "AmountAtOrAboveThreshold", "DamageTypeRequiresExpert",
            "RequiredDocumentsPresent", "RequiredDocumentsMissing", "LateDocumentsCompleted",
        }));
    }
}
