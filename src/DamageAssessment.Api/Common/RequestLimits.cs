namespace DamageAssessment.Api.Common;

/// <summary>Fixed, documented limits (business-logic.md section 12).</summary>
internal static class RequestLimits
{
    public const int MaxBodyBytes = 64 * 1024;
}
