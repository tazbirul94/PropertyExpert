namespace DamageAssessment.Api.AssessmentRequests.Contracts;

/// <summary>Body of <c>GET .../history</c>: the entries, oldest first.</summary>
public sealed record HistoryResponse(IReadOnlyList<HistoryEntryResponse> Items);
