namespace DamageAssessment.Application.AssessmentRequests;

/// <summary>The ETag of a request is its version as a quoted integer, for example <c>"3"</c> (BL-72).</summary>
public static class ETag
{
    public static string For(int version) => $"\"{version}\"";
}
