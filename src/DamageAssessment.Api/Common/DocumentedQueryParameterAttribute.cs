namespace DamageAssessment.Api.Common;

/// <summary>
/// Documents one query parameter that the action reads from <c>Request.Query</c> itself (Plan decision 13a). MVC binding would drop an
/// empty value and keep only what it can convert, but the list endpoint must see empty and repeated values to reject them (BL-83).
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
internal sealed class DocumentedQueryParameterAttribute(string name, string description) : Attribute
{
    public string Name { get; } = name;

    public string Description { get; } = description;
}
