using DamageAssessment.Api.Common;
using DamageAssessment.Application.AssessmentRequests;
using DamageAssessment.Application.Common;
using Microsoft.AspNetCore.Mvc;

namespace DamageAssessment.Api.AssessmentRequests;

/// <summary>Thin by design: read the body, call one handler, map the result to HTTP. No business rules here.</summary>
[ApiController]
[Route("api/assessment-requests")]
[ProducesResponseType<ApiProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
public sealed class AssessmentRequestsController(
    CreateAssessmentRequestHandler create,
    GetAssessmentRequestHandler get) : ControllerBase
{
    [HttpPost]
    [DocumentedRequestBody(typeof(CreateAssessmentRequestBody))]
    [ProducesResponseType<AssessmentRequestResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<AssessmentRequestResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ApiProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ApiProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        var body = await BoundedBodyReader.ReadAsync(Request, RequestLimits.MaxBodyBytes, cancellationToken);
        if (body is null)
        {
            return this.ProblemWith(
                StatusCodes.Status413PayloadTooLarge, ErrorCodes.PayloadTooLarge, $"The request body must not exceed {RequestLimits.MaxBodyBytes / 1024} KiB.");
        }

        var result = await create.HandleAsync(User.GetCorporationId(), body, cancellationToken);
        if (!result.IsSuccess)
        {
            return this.Problem(result.Error);
        }

        var response = AssessmentRequestResponse.From(result.Value.Request);
        Response.Headers.ETag = ETagFormat.For(result.Value.Request.Version);
        return result.Value.Created
            ? CreatedAtAction(nameof(GetById), new { id = response.Id }, response)
            : Ok(response);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<AssessmentRequestResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await get.HandleAsync(User.GetCorporationId(), id, cancellationToken);
        if (!result.IsSuccess)
        {
            return this.Problem(result.Error);
        }

        Response.Headers.ETag = ETagFormat.For(result.Value.Version);
        return Ok(AssessmentRequestResponse.From(result.Value));
    }
}
