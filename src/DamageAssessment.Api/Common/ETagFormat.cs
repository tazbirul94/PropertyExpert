namespace DamageAssessment.Api.Common;

/// <summary>The ETag of a request is its version as a quoted integer, for example <c>"3"</c> (BL-72).</summary>
internal static class ETagFormat
{
    public static string For(int version) => $"\"{version}\"";
}
