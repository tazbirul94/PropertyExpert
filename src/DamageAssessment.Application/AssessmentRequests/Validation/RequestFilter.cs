using DamageAssessment.Domain.AssessmentRequests;

namespace DamageAssessment.Application.AssessmentRequests.Validation;

/// <summary>A validated list query (BL-83). <see cref="CreatedFrom"/> is inclusive, <see cref="CreatedTo"/> exclusive; both are UTC.</summary>
public sealed record RequestFilter(
    AssessmentStatus? Status,
    ReviewRoute? Route,
    string? CountryCode,
    DateTimeOffset? CreatedFrom,
    DateTimeOffset? CreatedTo,
    int PageSize,
    PageCursor? After);
