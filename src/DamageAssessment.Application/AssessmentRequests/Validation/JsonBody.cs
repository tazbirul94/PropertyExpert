using System.Text.Json;

namespace DamageAssessment.Application.AssessmentRequests.Validation;

/// <summary>Reading a hand-parsed request body (Plan decision 3); shared by every endpoint that takes a JSON object.</summary>
internal static class JsonBody
{
    /// <summary>True when the bytes are one JSON object. The caller owns and disposes <paramref name="document"/>.</summary>
    public static bool TryParseObject(ReadOnlyMemory<byte> body, out JsonDocument document)
    {
        document = null!;
        try
        {
            var parsed = JsonDocument.Parse(body);
            if (parsed.RootElement.ValueKind != JsonValueKind.Object)
            {
                parsed.Dispose();
                return false;
            }

            document = parsed;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
