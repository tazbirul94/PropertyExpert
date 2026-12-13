namespace DamageAssessment.Api.Common;

/// <summary>
/// Names the documentation-only type of a hand-parsed request body (Plan decision 13a) so the OpenAPI document can describe
/// it. Deliberately not <c>[Consumes]</c>: that would answer 415 before the 404/428/412 checks of section 10.1.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class DocumentedRequestBodyAttribute(Type bodyType) : Attribute
{
    public Type BodyType { get; } = bodyType;
}
