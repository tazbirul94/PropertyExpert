using DamageAssessment.Domain.AssessmentRequests;
using static DamageAssessment.UnitTests.AssessmentRequests.AssessmentRequestTestData;

namespace DamageAssessment.UnitTests.AssessmentRequests;

[TestFixture]
public class DocumentHandlingTests
{
    private static DocumentType[] Many(int count) => Enumerable.Repeat(DocumentType.Other, count).ToArray();

    [Test, Property("Rule", "BL-60")]
    public void Documents_AreLimitedToTwentyInTotal_CountingDuplicatesAndTheOriginalOnes()
    {
        var request = Create(Intake(isEmergency: true, documents: Many(15)));

        Assert.That(request.AddDocuments(Many(5), Now.AddMinutes(1)), Is.EqualTo(ChangeResult.Applied));
        Assert.That(request.Documents, Has.Count.EqualTo(20));
        Assert.That(request.AddDocuments(Many(1), Now.AddMinutes(2)), Is.EqualTo(ChangeResult.DocumentLimitExceeded));
        Assert.That(request.Documents, Has.Count.EqualTo(20));
    }

    [Test, Property("Rule", "BL-60")]
    public void RejectedDocumentLimit_LeavesVersionAndHistoryUntouched()
    {
        var request = Create(Intake(isEmergency: true, documents: Many(20)));

        request.AddDocuments(Many(1), Now.AddMinutes(1));

        Assert.That(request.Version, Is.EqualTo(1));
        Assert.That(request.History, Has.Count.EqualTo(1));
    }

    [TestCase(AssessmentStatus.Open)]
    [TestCase(AssessmentStatus.InReview)]
    [Property("Rule", "BL-61"), Property("Rule", "BL-78"), Property("Rule", "BL-90")]
    public void DocumentsAddedInOpenOrInReview_AreStored_WithoutChangingStatusOrRoute(AssessmentStatus status)
    {
        var request = InStatus(status);
        var routeBefore = request.Route;
        var reasonBefore = request.RoutingReason;

        var result = request.AddDocuments([DocumentType.Other], Now.AddHours(1));

        Assert.That(result, Is.EqualTo(ChangeResult.Applied));
        Assert.That(request.Documents, Has.Member(DocumentType.Other));
        Assert.That(request.Status, Is.EqualTo(status));
        Assert.That(request.Route, Is.EqualTo(routeBefore));
        Assert.That(request.RoutingReason, Is.EqualTo(reasonBefore));
        var entry = request.History[^1];
        Assert.That(entry.Trigger, Is.EqualTo(AuditTrigger.DocumentsAdded));
        Assert.That(entry.StatusChanged, Is.False, "no status change, so no notification event (BL-90)");
        Assert.That(entry.Version, Is.EqualTo(request.Version));
    }

    [TestCase(AssessmentStatus.Completed)]
    [TestCase(AssessmentStatus.Cancelled)]
    [Property("Rule", "BL-61")]
    public void DocumentsAddedInCompletedOrCancelled_AreRejected(AssessmentStatus status)
    {
        var request = InStatus(status);
        var version = request.Version;
        var documentCount = request.Documents.Count;

        var result = request.AddDocuments([DocumentType.Other], Now.AddHours(1));

        Assert.That(result, Is.EqualTo(ChangeResult.NotAllowedInStatus));
        Assert.That(request.Version, Is.EqualTo(version));
        Assert.That(request.Documents, Has.Count.EqualTo(documentCount));
    }

    [Test, Property("Rule", "BL-63")]
    public void DocumentLimit_IsCheckedBeforeTheStatus_BecauseAnInvalidBodyComesFirst()
    {
        var request = InStatus(AssessmentStatus.Completed);

        var result = request.AddDocuments(Many(21), Now.AddHours(1));

        Assert.That(result, Is.EqualTo(ChangeResult.DocumentLimitExceeded));
    }

    [Test, Property("Rule", "BL-64")]
    public void LateDocuments_ThatLeaveSomethingMissing_KeepAwaitingDocuments_AndShrinkTheMissingList()
    {
        var request = AwaitingDocuments();

        var result = request.AddDocuments([DocumentType.DamagePhoto], Now.AddMinutes(10));

        Assert.That(result, Is.EqualTo(ChangeResult.Applied));
        Assert.That(request.Status, Is.EqualTo(AssessmentStatus.AwaitingDocuments));
        Assert.That(request.Route, Is.EqualTo(ReviewRoute.ManualReview));
        Assert.That(request.MissingDocuments, Is.EqualTo(new[] { MissingDocument.InvoiceOrCostEstimate }));
        Assert.That(request.History[^1].Trigger, Is.EqualTo(AuditTrigger.DocumentsAdded));
        Assert.That(request.History[^1].StatusChanged, Is.False);
    }

    [TestCase(DocumentType.Invoice)]
    [TestCase(DocumentType.CostEstimate)]
    [Property("Rule", "BL-62"), Property("Rule", "BL-53"), Property("Rule", "BL-33"), Property("Rule", "BL-51")]
    public void LateDocuments_ThatCompleteTheRequest_OpenIt_AndRouteToAutomaticReview(DocumentType financialDocument)
    {
        var request = AwaitingDocuments(DocumentType.DamagePhoto); // original photo + late invoice or estimate

        var result = request.AddDocuments([financialDocument], Now.AddMinutes(10));

        Assert.That(result, Is.EqualTo(ChangeResult.Applied));
        Assert.That(request.Status, Is.EqualTo(AssessmentStatus.Open));
        Assert.That(request.Route, Is.EqualTo(ReviewRoute.AutomaticReview));
        Assert.That(request.RoutingReason, Is.EqualTo(RoutingReason.LateDocumentsCompleted));
        Assert.That(request.MissingDocuments, Is.Empty);
        var entry = request.History[^1];
        Assert.That(entry.Trigger, Is.EqualTo(AuditTrigger.DocumentsAdded));
        Assert.That((entry.StatusBefore, entry.StatusAfter), Is.EqualTo((AssessmentStatus.AwaitingDocuments, AssessmentStatus.Open)));
        Assert.That((entry.RouteBefore, entry.RouteAfter), Is.EqualTo((ReviewRoute.ManualReview, ReviewRoute.AutomaticReview)));
        Assert.That(entry.StatusChanged, Is.True, "AwaitingDocuments to Open is a status change, so an event is produced (BL-90)");
    }

    [Test, Property("Rule", "BL-53")]
    public void LateDocuments_CompleteTheRequest_ByCombiningSeveralAdditions()
    {
        var request = AwaitingDocuments();

        request.AddDocuments([DocumentType.DamagePhoto], Now.AddMinutes(1));
        request.AddDocuments([DocumentType.Invoice], Now.AddMinutes(2));

        Assert.That(request.Status, Is.EqualTo(AssessmentStatus.Open));
        Assert.That(request.Version, Is.EqualTo(3));
    }

    [Test, Property("Rule", "BL-60")]
    public void EmptyDocumentList_IsAProgrammingError_BecauseInputValidationRejectsItEarlier()
    {
        var request = Open();

        Assert.That(() => request.AddDocuments([], Now.AddMinutes(1)), Throws.InstanceOf<ArgumentException>());
    }
}
