namespace DamageAssessment.Api.Common;

/// <summary>
/// Gives every request a correlation id (NFR-07): the caller's <c>X-Correlation-Id</c> if it is safe, else a new one.
/// It becomes the trace identifier (so problem details carry it), a response header and a logging scope that every
/// log line of the request inherits.
/// </summary>
internal sealed class CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
{
    public const string HeaderName = "X-Correlation-Id";
    private const int MaxLength = 64;

    public async Task InvokeAsync(HttpContext context)
    {
        var supplied = context.Request.Headers[HeaderName].ToString();
        var correlationId = IsSafe(supplied) ? supplied : Guid.NewGuid().ToString("N");

        context.TraceIdentifier = correlationId;
        // OnStarting, not a direct assignment: the exception handler clears the response headers.
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        using (logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = correlationId }))
        {
            await next(context);
        }
    }

    // Letters, digits, '-', '_' and '.' only: the value is echoed into headers and logs, so it must not carry control characters.
    private static bool IsSafe(string value) =>
        value.Length is > 0 and <= MaxLength && value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.');
}
