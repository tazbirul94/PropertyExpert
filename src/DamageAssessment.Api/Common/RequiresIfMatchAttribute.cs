namespace DamageAssessment.Api.Common;

/// <summary>Marks a changing endpoint so the OpenAPI document lists the required <c>If-Match</c> header (BL-70). Documentation only.</summary>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class RequiresIfMatchAttribute : Attribute;
