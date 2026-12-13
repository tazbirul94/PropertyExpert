using DamageAssessment.Domain.AssessmentRequests;
using static DamageAssessment.UnitTests.AssessmentRequests.AssessmentRequestTestData;

namespace DamageAssessment.UnitTests.AssessmentRequests;

[TestFixture]
public class AssessmentRequestCreationTests
{
    [Test, Property("Rule", "BL-50"), Property("Rule", "BL-30")]
    public void ManualReviewRequest_StartsAwaitingDocuments_WithMissingDocumentsListed()
    {
        var request = AwaitingDocuments(DocumentType.Other);

        Assert.That(request.Route, Is.EqualTo(ReviewRoute.ManualReview));
        Assert.That(request.Status, Is.EqualTo(AssessmentStatus.AwaitingDocuments));
        Assert.That(request.RoutingReason, Is.EqualTo(RoutingReason.RequiredDocumentsMissing));
        Assert.That(request.MissingDocuments, Is.EqualTo(new[] { MissingDocument.DamagePhoto, MissingDocument.InvoiceOrCostEstimate }));
    }

    [TestCase(true, ReviewRoute.ExpertReview)]
    [TestCase(false, ReviewRoute.AutomaticReview)]
    [Property("Rule", "BL-50")]
    public void NonManualRequest_StartsOpen_WithNoMissingDocuments(bool isEmergency, ReviewRoute expectedRoute)
    {
        var request = Create(Intake(isEmergency: isEmergency, documents: [DocumentType.DamagePhoto, DocumentType.CostEstimate]));

        Assert.That(request.Route, Is.EqualTo(expectedRoute));
        Assert.That(request.Status, Is.EqualTo(AssessmentStatus.Open));
        Assert.That(request.MissingDocuments, Is.Empty);
    }

    [Test, Property("Rule", "BL-50"), Property("Rule", "BL-31")]
    public void ExpertRequest_WithoutDocuments_StartsOpen_AndListsNothingMissing()
    {
        var request = Create(Intake(isEmergency: true));

        Assert.That(request.Status, Is.EqualTo(AssessmentStatus.Open));
        Assert.That(request.MissingDocuments, Is.Empty);
    }

    [Test, Property("Rule", "BL-75"), Property("Rule", "BL-77"), Property("Rule", "BL-79")]
    public void Creation_WritesTheFirstHistoryEntry_WithoutBeforeValues()
    {
        var request = Open();

        Assert.That(request.Version, Is.EqualTo(1));
        Assert.That(request.History, Has.Count.EqualTo(1));
        var entry = request.History[0];
        Assert.That(entry.Version, Is.EqualTo(1));
        Assert.That(entry.Trigger, Is.EqualTo(AuditTrigger.Created));
        Assert.That(entry.StatusBefore, Is.Null);
        Assert.That(entry.RouteBefore, Is.Null);
        Assert.That(entry.StatusAfter, Is.EqualTo(AssessmentStatus.Open));
        Assert.That(entry.RouteAfter, Is.EqualTo(ReviewRoute.AutomaticReview));
        Assert.That(entry.OccurredAtUtc, Is.EqualTo(Now));
        Assert.That(entry.StatusChanged, Is.True, "creation produces a notification event (BL-90)");
    }

    [Test, Property("Rule", "BL-42")]
    public void SubmittedDocuments_AreKeptSeparately_FromTheCurrentDocuments()
    {
        var request = AwaitingDocuments(DocumentType.Other);

        request.AddDocuments([DocumentType.DamagePhoto], Now.AddMinutes(5));

        Assert.That(request.SubmittedDocuments, Is.EqualTo(new[] { DocumentType.Other }));
        Assert.That(request.Documents, Is.EqualTo(new[] { DocumentType.Other, DocumentType.DamagePhoto }));
    }

    [Test, Property("Rule", "BL-86")]
    public void Creation_StoresTheSubmittedFieldsAndTimestamps()
    {
        var request = Create(Intake(amount: 4_200.50m, damageType: DamageType.Storm, documents: [DocumentType.Invoice]));

        Assert.That(request.ExternalOrderId, Is.EqualTo("ORD-2026-001"));
        Assert.That(request.CountryCode, Is.EqualTo("DE"));
        Assert.That(request.Currency, Is.EqualTo("EUR"));
        Assert.That(request.EstimatedDamageAmount, Is.EqualTo(4_200.50m));
        Assert.That(request.DamageType, Is.EqualTo(DamageType.Storm));
        Assert.That(request.IncidentDate, Is.EqualTo(new DateOnly(2026, 11, 18)));
        Assert.That(request.CreatedAtUtc, Is.EqualTo(Now));
        Assert.That(request.UpdatedAtUtc, Is.EqualTo(Now));
    }
}
