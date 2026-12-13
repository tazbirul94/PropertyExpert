namespace DamageAssessment.Application.AssessmentRequests.Validation;

/// <summary>
/// The query string of the list endpoint as received: every value given for each parameter, <c>null</c> or empty when the parameter is
/// absent. Repeated and empty values are kept so <see cref="ListQueryParser"/> can reject them (BL-83).
/// </summary>
public sealed record ListRequestsQuery(
    IReadOnlyList<string>? Status,
    IReadOnlyList<string>? Route,
    IReadOnlyList<string>? CountryCode,
    IReadOnlyList<string>? CreatedFrom,
    IReadOnlyList<string>? CreatedTo,
    IReadOnlyList<string>? PageSize,
    IReadOnlyList<string>? Cursor);
