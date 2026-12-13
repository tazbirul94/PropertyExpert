using DamageAssessment.Application.Common;
using Microsoft.AspNetCore.Mvc;

namespace DamageAssessment.Api.Common;

internal static class ProblemExtensions
{
    /// <summary>Turns an expected failure into an RFC 9457 response with its stable <c>code</c> and, for validation, every failing field (BL-87).</summary>
    public static IActionResult Problem(this ControllerBase controller, AppError error)
    {
        var status = error.Kind switch
        {
            ErrorKind.Validation => StatusCodes.Status400BadRequest,
            ErrorKind.NotFound => StatusCodes.Status404NotFound,
            ErrorKind.Conflict => StatusCodes.Status409Conflict,
            ErrorKind.PreconditionRequired => StatusCodes.Status428PreconditionRequired,
            ErrorKind.PreconditionFailed => StatusCodes.Status412PreconditionFailed,
            ErrorKind.PayloadTooLarge => StatusCodes.Status413PayloadTooLarge,
            _ => throw new ArgumentOutOfRangeException(nameof(error), error.Kind, "Unmapped error kind."),
        };
        return controller.ProblemWith(status, error.Code, error.Message, error.Fields);
    }

    public static IActionResult ProblemWith(
        this ControllerBase controller, int status, string code, string detail, IReadOnlyList<FieldError>? fields = null)
    {
        var problem = controller.ProblemDetailsFactory.CreateProblemDetails(controller.HttpContext, status, detail: detail);
        problem.Extensions["code"] = code;
        if (fields is not null)
        {
            problem.Extensions["errors"] = fields.Select(f => new { field = f.Field, message = f.Message });
        }

        return new ObjectResult(problem) { StatusCode = status, ContentTypes = { "application/problem+json" } };
    }
}
