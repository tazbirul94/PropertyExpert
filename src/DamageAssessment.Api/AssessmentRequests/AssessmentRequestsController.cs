using DamageAssessment.Api.Common;
using DamageAssessment.Application.AssessmentRequests;
using DamageAssessment.Application.Common;
using DamageAssessment.Domain.AssessmentRequests;
using Microsoft.AspNetCore.Mvc;

namespace DamageAssessment.Api.AssessmentRequests;

/// <summary>Thin by design: read the body, call one handler, map the result to HTTP. No business rules here.</summary>
[ApiController]
[Route("api/assessment-requests")]
[ProducesResponseType<ApiProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
public sealed class AssessmentRequestsController(
    CreateAssessmentRequestHandler create,
    GetAssessmentRequestHandler get,
    AddDocumentsHandler addDocuments,
    TransitionHandler transition,
    GetHistoryHandler history) : ControllerBase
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
        Response.Headers.ETag = ETag.For(result.Value.Request.Version);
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

        Response.Headers.ETag = ETag.For(result.Value.Version);
        return Ok(AssessmentRequestResponse.From(result.Value));
    }

    [HttpPost("{id:guid}/documents")]
    [DocumentedRequestBody(typeof(AddDocumentsBody))]
    [RequiresIfMatch]
    [ProducesResponseType<AssessmentRequestResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ApiProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ApiProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ApiProblemDetails>(StatusCodes.Status412PreconditionFailed, "application/problem+json")]
    [ProducesResponseType<ApiProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    [ProducesResponseType<ApiProblemDetails>(StatusCodes.Status428PreconditionRequired, "application/problem+json")]
    public Task<IActionResult> AddDocuments(Guid id, CancellationToken cancellationToken) =>
        Change((readBody, ifMatch) => addDocuments.HandleAsync(User.GetCorporationId(), id, ifMatch, readBody, cancellationToken));

    [HttpPost("{id:guid}/transitions")]
    [DocumentedRequestBody(typeof(TransitionBody))]
    [RequiresIfMatch]
    [ProducesResponseType<AssessmentRequestResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ApiProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ApiProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ApiProblemDetails>(StatusCodes.Status412PreconditionFailed, "application/problem+json")]
    [ProducesResponseType<ApiProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    [ProducesResponseType<ApiProblemDetails>(StatusCodes.Status428PreconditionRequired, "application/problem+json")]
    public Task<IActionResult> Transition(Guid id, CancellationToken cancellationToken) =>
        Change((readBody, ifMatch) => transition.HandleAsync(User.GetCorporationId(), id, ifMatch, readBody, cancellationToken));

    [HttpGet("{id:guid}/history")]
    [ProducesResponseType<HistoryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> GetHistory(Guid id, CancellationToken cancellationToken)
    {
        var result = await history.HandleAsync(User.GetCorporationId(), id, cancellationToken);
        return result.IsSuccess
            ? Ok(new HistoryResponse([.. result.Value.Select(HistoryEntryResponse.From)]))
            : this.Problem(result.Error);
    }

    // Both change endpoints: If-Match header, one handler call, 200 with the new ETag. The handler answers in the order of
    // section 10.1 and reads the body only after 404, 428 and 412 (BL-89); the bounded reader never buffers more than the limit.
    private async Task<IActionResult> Change(Func<BodyReader, string?, Task<Result<AssessmentRequest>>> handle)
    {
        BodyReader readBody = cancellationToken => BoundedBodyReader.ReadAsync(Request, RequestLimits.MaxBodyBytes, cancellationToken);

        // An absent or empty header is "missing" (428); anything else is compared exactly by the handler (412).
        var ifMatch = string.IsNullOrWhiteSpace(Request.Headers.IfMatch.ToString()) ? null : Request.Headers.IfMatch.ToString();
        var result = await handle(readBody, ifMatch);
        if (!result.IsSuccess)
        {
            return this.Problem(result.Error);
        }

        Response.Headers.ETag = ETag.For(result.Value.Version);
        return Ok(AssessmentRequestResponse.From(result.Value));
    }
}
