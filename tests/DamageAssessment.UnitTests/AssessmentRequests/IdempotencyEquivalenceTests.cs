using DamageAssessment.Domain.AssessmentRequests;
using static DamageAssessment.UnitTests.AssessmentRequests.AssessmentRequestTestData;

namespace DamageAssessment.UnitTests.AssessmentRequests;

[TestFixture]
public class IdempotencyEquivalenceTests
{
    private static IntakeData Baseline(params DocumentType[] documents) => Intake(documents: documents);

    [Test, Property("Rule", "BL-41")]
    public void SameData_IsEquivalent()
    {
        var request = Create(Baseline(DocumentType.DamagePhoto, DocumentType.Invoice));

        Assert.That(request.IsEquivalentTo(Baseline(DocumentType.DamagePhoto, DocumentType.Invoice)), Is.True);
    }

    [Test, Property("Rule", "BL-41")]
    public void Documents_AreComparedAsASet_OrderAndDuplicatesDoNotMatter()
    {
        var request = Create(Baseline(DocumentType.Invoice));

        Assert.That(request.IsEquivalentTo(Baseline(DocumentType.Invoice, DocumentType.Invoice)), Is.True);
        Assert.That(request.IsEquivalentTo(Baseline(DocumentType.Invoice, DocumentType.DamagePhoto)), Is.False);
        Assert.That(
            Create(Baseline(DocumentType.Invoice, DocumentType.DamagePhoto)).IsEquivalentTo(Baseline(DocumentType.DamagePhoto, DocumentType.Invoice)),
            Is.True);
    }

    [Test, Property("Rule", "BL-41")]
    public void Amount_IsComparedNumerically()
    {
        var request = Create(Intake(amount: 4200.5m));

        Assert.That(request.IsEquivalentTo(Intake(amount: 4200.50m)), Is.True);
        Assert.That(request.IsEquivalentTo(Intake(amount: 4200.51m)), Is.False);
    }

    [Test, Property("Rule", "BL-41")]
    public void EveryOtherField_MakesTheRequestDifferent()
    {
        var request = Create(Baseline());
        var same = Baseline();

        Assert.That(request.IsEquivalentTo(same with { ExternalOrderId = "ORD-2026-002" }), Is.False);
        Assert.That(request.IsEquivalentTo(same with { ExternalOrderId = "ord-2026-001" }), Is.False, "case-sensitive");
        Assert.That(request.IsEquivalentTo(same with { CountryCode = "US", Currency = "USD" }), Is.False);
        Assert.That(request.IsEquivalentTo(same with { DamageType = DamageType.Fire }), Is.False);
        Assert.That(request.IsEquivalentTo(same with { IncidentDate = same.IncidentDate.AddDays(1) }), Is.False);
        Assert.That(request.IsEquivalentTo(same with { IsEmergency = true }), Is.False);
    }

    [Test, Property("Rule", "BL-42")]
    public void Comparison_UsesTheOriginalSubmission_NotTheCurrentDocuments()
    {
        var request = AwaitingDocuments();
        request.AddDocuments([DocumentType.DamagePhoto, DocumentType.Invoice], Now.AddMinutes(1));
        request.Apply(TransitionAction.Start, Now.AddMinutes(2));

        Assert.That(request.IsEquivalentTo(Baseline()), Is.True, "identical resubmission of the original data");
        Assert.That(request.IsEquivalentTo(Baseline(DocumentType.DamagePhoto, DocumentType.Invoice)), Is.False, "the current documents are not the original");
    }
}
