using DamageAssessment.Api.Common;
using DamageAssessment.Domain.AssessmentRequests;
using Microsoft.AspNetCore.Mvc;

namespace DamageAssessment.IntegrationTests;

/// <summary>
/// Test-only endpoints under /api, so the Phase 3 foundation (authentication, tenant resolution, problem details,
/// logging) can be tested before the real endpoints exist. Registered by <see cref="TestApiFactory"/> only.
/// </summary>
[ApiController]
[Route("api/test")]
public sealed partial class ProbeController(ILogger<ProbeController> logger) : ControllerBase
{
    [HttpGet("whoami")]
    public IActionResult WhoAmI()
    {
        ProbeReached();
        return Ok(new { corporationId = User.GetCorporationId() });
    }

    [HttpPost("whoami")]
    public IActionResult WhoAmIWithBody([FromBody] System.Text.Json.JsonElement body) => Ok(new { corporationId = User.GetCorporationId() });

    [HttpGet("enum")]
    public IActionResult EnumResponse() => Ok(new { status = AssessmentStatus.AwaitingDocuments, route = ReviewRoute.ManualReview });

    [HttpGet("boom")]
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822", Justification = "An action must be an instance method.")]
    public IActionResult Boom() => throw new InvalidOperationException("secret internal detail");

    [LoggerMessage(Level = LogLevel.Information, Message = "Probe reached")]
    private partial void ProbeReached();
}
