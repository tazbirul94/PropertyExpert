using DamageAssessment.Domain.AssessmentRequests;
using DamageAssessment.Domain.Corporations;

namespace DamageAssessment.UnitTests.AssessmentRequests;

/// <summary>Builders for valid requests in each status. Time is always passed in explicitly (NFR-06).</summary>
internal static class AssessmentRequestTestData
{
    public static readonly DateTimeOffset Now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    public static readonly RoutingConfiguration Configuration = RoutingConfiguration.For(10_000m, null, [DamageType.Fire]);

    public static IntakeData Intake(
        decimal amount = 4_200.50m,
        DamageType damageType = DamageType.Water,
        bool isEmergency = false,
        params DocumentType[] documents) =>
        new("ORD-2026-001", "DE", "EUR", amount, damageType, new DateOnly(2026, 11, 18), isEmergency, documents);

    public static AssessmentRequest Create(IntakeData intake) =>
        AssessmentRequest.Create(Guid.NewGuid(), Guid.NewGuid(), intake, Configuration, Now);

    /// <summary>Photo and invoice: routed to AutomaticReview, status Open.</summary>
    public static AssessmentRequest Open() =>
        Create(Intake(documents: [DocumentType.DamagePhoto, DocumentType.Invoice]));

    /// <summary>No documents: routed to ManualReview, status AwaitingDocuments.</summary>
    public static AssessmentRequest AwaitingDocuments(params DocumentType[] documents) =>
        Create(Intake(documents: documents));

    public static AssessmentRequest InStatus(AssessmentStatus status)
    {
        var request = status == AssessmentStatus.AwaitingDocuments ? AwaitingDocuments() : Open();
        var at = Now.AddMinutes(1);

        switch (status)
        {
            case AssessmentStatus.InReview:
                request.Apply(TransitionAction.Start, at);
                break;
            case AssessmentStatus.Completed:
                request.Apply(TransitionAction.Start, at);
                request.Apply(TransitionAction.Complete, at);
                break;
            case AssessmentStatus.Cancelled:
                request.Apply(TransitionAction.Cancel, at);
                break;
        }

        Assert.That(request.Status, Is.EqualTo(status), "test setup must reach the requested status");
        return request;
    }
}
