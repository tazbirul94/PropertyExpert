using System.Text;
using System.Text.Json;
using DamageAssessment.Application.Common;

namespace DamageAssessment.Application.AssessmentRequests.Validation;

/// <summary>Reading single members of a hand-parsed JSON body (Plan decision 3); each problem becomes a field error.</summary>
internal static class JsonFields
{
    // Strict: a lone surrogate throws instead of being replaced silently. Such text cannot be stored by PostgreSQL.
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    internal static T? ReadEnum<T>(JsonElement body, string field, bool required, List<FieldError> errors)
        where T : struct, Enum
    {
        if (!TryGetMember(body, field, JsonValueKind.String, "a string", errors, out var element, required))
        {
            return null;
        }

        return TryParseEnum<T>(element.GetString()!, out var value)
            ? value
            : AddError<T>(errors, field, EnumMessage<T>());
    }

    /// <summary>The one wording of "not a defined name", shared by body and query-string validation.</summary>
    internal static string EnumMessage<T>()
        where T : struct, Enum => $"Must be one of: {string.Join(", ", Enum.GetNames<T>())} (case-sensitive).";

    // Enum.TryParse would accept numbers ("1") and ignore case by option; the contract is the exact name only (BL-20).
    internal static bool TryParseEnum<T>(string text, out T value)
        where T : struct, Enum
    {
        value = default;
        return Enum.GetNames<T>().Contains(text, StringComparer.Ordinal) && Enum.TryParse(text, ignoreCase: false, out value);
    }

    internal static T? AddError<T>(List<FieldError> errors, string field, string message)
        where T : struct
    {
        errors.Add(new FieldError(field, message));
        return null;
    }

    /// <summary>Finds a member of the right JSON type; a missing or null member is "required", a wrong type is reported once.</summary>
    internal static bool TryGetMember(
        JsonElement body, string field, JsonValueKind expected, string expectedText, List<FieldError> errors, out JsonElement element, bool required = true)
    {
        if (!body.TryGetProperty(field, out element) || element.ValueKind == JsonValueKind.Null)
        {
            if (required)
            {
                errors.Add(new FieldError(field, "Is required."));
            }

            return false;
        }

        if (element.ValueKind != expected)
        {
            errors.Add(new FieldError(field, $"Must be {expectedText}."));
            return false;
        }

        if (expected == JsonValueKind.String && !TryGetText(element, out _))
        {
            errors.Add(new FieldError(field, "Must be valid text."));
            return false;
        }

        return true;
    }

    /// <summary>The string value, or false for text that is not valid Unicode (for example a lone surrogate such as "\ud800").</summary>
    internal static bool TryGetText(JsonElement element, out string text)
    {
        try
        {
            text = element.GetString()!;
            StrictUtf8.GetByteCount(text);
            return true;
        }
        catch (Exception ex) when (ex is InvalidOperationException or EncoderFallbackException)
        {
            text = string.Empty;
            return false;
        }
    }
}
