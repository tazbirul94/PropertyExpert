namespace DamageAssessment.Api.Common;

/// <summary>Documentation only: the shape of every error response (BL-87), RFC 9457 plus the stable <c>code</c>.</summary>
public sealed record ApiProblemDetails
{
    public string? Type { get; init; }

    public string? Title { get; init; }

    public int? Status { get; init; }

    public string? Detail { get; init; }

    public string? Instance { get; init; }

    /// <summary>Stable machine-readable error code (BL-88).</summary>
    public required string Code { get; init; }

    /// <summary>The correlation id of the request (NFR-07).</summary>
    public required string TraceId { get; init; }
}
