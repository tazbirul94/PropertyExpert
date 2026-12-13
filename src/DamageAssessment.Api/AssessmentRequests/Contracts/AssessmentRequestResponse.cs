using DamageAssessment.Domain.AssessmentRequests;

namespace DamageAssessment.Api.AssessmentRequests.Contracts;

/// <summary>The representation of a request on the wire (BL-86). Times are UTC with a <c>Z</c> suffix.</summary>
public sealed record AssessmentRequestResponse(
    Guid Id,
    string ExternalOrderId,
    AssessmentStatus Status,
    ReviewRoute Route,
    RoutingReason RoutingReason,
    IReadOnlyList<MissingDocument> MissingDocuments,
    IReadOnlyList<DocumentType> Documents,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc)
{
    public static AssessmentRequestResponse From(AssessmentRequest request) => new(
        request.Id,
        request.ExternalOrderId,
        request.Status,
        request.Route,
        request.RoutingReason,
        request.MissingDocuments,
        request.Documents,
        request.CreatedAtUtc.UtcDateTime,
        request.UpdatedAtUtc.UtcDateTime);
}
