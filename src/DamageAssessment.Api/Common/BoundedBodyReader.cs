namespace DamageAssessment.Api.Common;

internal static class BoundedBodyReader
{
    /// <summary>
    /// Reads the request body, or returns null when it is larger than <paramref name="maxBytes"/> (BL-87: 413). Reads at most
    /// one byte more than the limit, so an oversized or endless body is never buffered.
    /// </summary>
    public static async Task<byte[]?> ReadAsync(HttpRequest request, int maxBytes, CancellationToken cancellationToken)
    {
        if (request.ContentLength > maxBytes)
        {
            return null;
        }

        using var buffer = new MemoryStream();
        var chunk = new byte[8192];
        int read;
        while ((read = await request.Body.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > maxBytes)
            {
                return null;
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }
}
