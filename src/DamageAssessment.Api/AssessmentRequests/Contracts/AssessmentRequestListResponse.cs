namespace DamageAssessment.Api.AssessmentRequests.Contracts;

/// <summary>One page of the list (BL-82): <c>nextCursor</c> is <c>null</c> on the last page.</summary>
public sealed record AssessmentRequestListResponse(IReadOnlyList<AssessmentRequestResponse> Items, string? NextCursor);
