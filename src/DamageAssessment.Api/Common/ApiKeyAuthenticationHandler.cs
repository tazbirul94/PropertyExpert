using System.Security.Claims;
using System.Text.Encodings.Web;
using DamageAssessment.Application.Corporations;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace DamageAssessment.Api.Common;

/// <summary>
/// Resolves the calling corporation from <c>X-Api-Key</c> (BL-01). A missing, empty, repeated or unknown key is not
/// authenticated and the challenge answers 401 problem details (BL-02). The key is never logged (NFR-14).
/// </summary>
internal sealed class ApiKeyAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    ICorporationDirectory corporations)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(ApiKeyDefaults.HeaderName, out var values))
        {
            return AuthenticateResult.NoResult();
        }

        if (values.Count != 1 || string.IsNullOrWhiteSpace(values[0]))
        {
            return AuthenticateResult.Fail("Invalid API key header.");
        }

        var corporationId = await corporations.FindIdByApiKeyAsync(values[0]!, Context.RequestAborted);
        if (corporationId is null)
        {
            return AuthenticateResult.Fail("Unknown API key.");
        }

        var identity = new ClaimsIdentity([new Claim(ApiKeyDefaults.CorporationIdClaim, corporationId.Value.ToString())], Scheme.Name);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name));
    }

    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.Headers.WWWAuthenticate = ApiKeyDefaults.Scheme;
        var problems = Context.RequestServices.GetRequiredService<IProblemDetailsService>();
        await problems.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = Context,
            ProblemDetails = { Status = StatusCodes.Status401Unauthorized, Title = "Unauthorized", Detail = "A valid X-Api-Key header is required." },
        });
    }
}
