using DamageAssessment.Application.Common;

namespace DamageAssessment.Api.Common;

/// <summary>
/// Every problem response carries a stable error <c>code</c> and the correlation id as <c>traceId</c> (BL-87).
/// A code set earlier by an endpoint is kept; otherwise it is derived from the status.
/// </summary>
internal static class ProblemDetailsCustomization
{
    public static void Apply(ProblemDetailsContext context)
    {
        var problem = context.ProblemDetails;
        problem.Extensions["traceId"] = context.HttpContext.TraceIdentifier;
        problem.Extensions.TryAdd("code", CodeFor(problem.Status ?? context.HttpContext.Response.StatusCode));
    }

    private static string CodeFor(int status) => status switch
    {
        StatusCodes.Status401Unauthorized => ErrorCodes.Unauthorized,
        StatusCodes.Status404NotFound => ErrorCodes.NotFound,
        StatusCodes.Status412PreconditionFailed => ErrorCodes.PreconditionFailed,
        StatusCodes.Status413PayloadTooLarge => ErrorCodes.PayloadTooLarge,
        StatusCodes.Status428PreconditionRequired => ErrorCodes.PreconditionRequired,
        StatusCodes.Status500InternalServerError => ErrorCodes.InternalError,
        _ => ErrorCodes.Error,
    };
}
