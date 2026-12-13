using DamageAssessment.Domain.AssessmentRequests;

namespace DamageAssessment.Application.AssessmentRequests.Queries;

/// <summary>One page of the list: the items and the cursor of the next page, <c>null</c> on the last page (BL-82).</summary>
public sealed record AssessmentRequestPage(IReadOnlyList<AssessmentRequest> Items, string? NextCursor);
