using System.Collections;
using DamageAssessment.Domain.AssessmentRequests;
using static DamageAssessment.UnitTests.AssessmentRequests.AssessmentRequestTestData;

namespace DamageAssessment.UnitTests.AssessmentRequests;

/// <summary>
/// The aggregate must own its state: exposing a <see cref="List{T}"/> as <see cref="IReadOnlyList{T}"/> lets any caller
/// cast it back and bypass the invariants (version, history, document limit, original intake data).
/// </summary>
[TestFixture]
public class AggregateEncapsulationTests
{
    private static AssessmentRequest Request() =>
        Create(Intake(documents: [DocumentType.DamagePhoto, DocumentType.Invoice]));

    [Test, Property("Rule", "BL-42")]
    public void SubmittedDocuments_CannotBeModifiedThroughACast()
    {
        var request = Request();

        Assert.That(request.SubmittedDocuments, Is.Not.InstanceOf<List<DocumentType>>());
        Assert.That(request.SubmittedDocuments, Is.Not.InstanceOf<DocumentType[]>());
        Assert.Throws<NotSupportedException>(() => ((IList<DocumentType>)request.SubmittedDocuments).Add(DocumentType.Other));
        Assert.Throws<NotSupportedException>(() => ((IList<DocumentType>)request.SubmittedDocuments).Clear());
        Assert.That(request.SubmittedDocuments, Is.EqualTo(new[] { DocumentType.DamagePhoto, DocumentType.Invoice }));
    }

    [Test, Property("Rule", "BL-60")]
    public void Documents_CannotBeModifiedThroughACast_SoTheLimitAndHistoryCannotBeBypassed()
    {
        var request = Request();

        Assert.That(request.Documents, Is.Not.InstanceOf<List<DocumentType>>());
        Assert.Throws<NotSupportedException>(() => ((IList<DocumentType>)request.Documents).Add(DocumentType.Other));
        Assert.Throws<NotSupportedException>(() => ((IList)request.Documents).Clear());
        Assert.That(request.Documents, Has.Count.EqualTo(2));
        Assert.That(request.Version, Is.EqualTo(1));
    }

    [Test, Property("Rule", "BL-76")]
    public void History_CannotBeModifiedThroughACast()
    {
        var request = Request();

        Assert.That(request.History, Is.Not.InstanceOf<List<HistoryEntry>>());
        Assert.Throws<NotSupportedException>(() => ((IList<HistoryEntry>)request.History).Clear());
        Assert.Throws<NotSupportedException>(() => ((IList<HistoryEntry>)request.History).RemoveAt(0));
        Assert.That(request.History, Has.Count.EqualTo(1));
    }

    [Test, Property("Rule", "BL-42")]
    public void CallerList_ChangedAfterCreate_DoesNotChangeTheAggregate()
    {
        var submitted = new List<DocumentType> { DocumentType.DamagePhoto, DocumentType.Invoice };
        var request = Create(Intake() with { Documents = submitted });

        submitted.Add(DocumentType.Other);

        Assert.That(request.SubmittedDocuments, Has.Count.EqualTo(2));
        Assert.That(request.Documents, Has.Count.EqualTo(2));
    }

    [Test, Property("Rule", "BL-60")]
    public void CallerList_ChangedAfterAddDocuments_DoesNotChangeTheAggregate()
    {
        var request = AwaitingDocuments();
        var added = new List<DocumentType> { DocumentType.DamagePhoto, DocumentType.Invoice };
        request.AddDocuments(added, Now.AddMinutes(1));

        added.Clear();

        Assert.That(request.Documents, Has.Count.EqualTo(2));
    }

    [Test, Property("Rule", "BL-42")]
    public void SubmittedDocuments_StayUnchanged_WhenDocumentsAreAddedLater()
    {
        var request = AwaitingDocuments();
        request.AddDocuments([DocumentType.DamagePhoto], Now.AddMinutes(1));

        Assert.That(request.SubmittedDocuments, Is.Empty);
        Assert.That(request.Documents, Has.Count.EqualTo(1));
    }
}
