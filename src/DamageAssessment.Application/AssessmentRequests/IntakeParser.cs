using System.Globalization;
using System.Text;
using System.Text.Json;
using DamageAssessment.Application.Common;
using DamageAssessment.Application.Corporations;
using DamageAssessment.Domain.AssessmentRequests;

namespace DamageAssessment.Application.AssessmentRequests;

/// <summary>
/// Reads the intake body field by field and collects every problem instead of stopping at the first (BL-20..BL-27).
/// Pure: the clock arrives as a date, configuration lookups happen afterwards in <see cref="ValidateCountry"/>.
/// </summary>
public static class IntakeParser
{
    private const int MaxExternalOrderIdLength = 64;
    private const int MaxDocuments = AssessmentRequest.MaxDocuments;
    private const decimal MinAmount = 0.01m;
    private const decimal MaxAmount = 9_999_999_999_999_999.99m;

    // Strict: a lone surrogate throws instead of being replaced silently. Such text cannot be stored by PostgreSQL.
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    public static ParsedIntake Parse(JsonElement body, DateOnly todayUtc, List<FieldError> errors)
    {
        return new ParsedIntake(
            ExternalOrderId: ReadExternalOrderId(body, errors),
            CountryCode: ReadCode(body, "countryCode", 2, errors),
            Currency: ReadCode(body, "currency", 3, errors),
            EstimatedDamageAmount: ReadAmount(body, errors),
            DamageType: ReadEnum<DamageType>(body, "damageType", required: true, errors),
            IncidentDate: ReadIncidentDate(body, todayUtc, errors),
            IsEmergency: ReadIsEmergency(body, errors),
            Documents: ReadDocuments(body, errors));
    }

    /// <summary>
    /// The country must be configured for the corporation and the currency must be that country's (BL-10, BL-24).
    /// A format error on a field is already reported by <see cref="Parse"/> and is not reported twice.
    /// </summary>
    public static void ValidateCountry(ParsedIntake parsed, CountryRouting? country, List<FieldError> errors)
    {
        if (parsed.CountryCode is null)
        {
            return;
        }

        if (country is null)
        {
            errors.Add(new FieldError("countryCode", "The country is not supported for this corporation."));
            return;
        }

        if (parsed.Currency is not null && parsed.Currency != country.Currency)
        {
            errors.Add(new FieldError("currency", $"The currency of {country.CountryCode} is {country.Currency}."));
        }
    }

    private static string? ReadExternalOrderId(JsonElement body, List<FieldError> errors)
    {
        const string field = "externalOrderId";
        if (!TryGetMember(body, field, JsonValueKind.String, "a string", errors, out var element))
        {
            return null;
        }

        var value = element.GetString()!.Trim();
        if (value.Length is 0 or > MaxExternalOrderIdLength)
        {
            errors.Add(new FieldError(field, $"Must be 1 to {MaxExternalOrderIdLength} characters after trimming."));
            return null;
        }

        // NUL and other control characters are not storable text and have no place in an order id.
        if (value.Any(char.IsControl))
        {
            errors.Add(new FieldError(field, "Must not contain control characters."));
            return null;
        }

        return value;
    }

    // Country and currency codes: only the format here; whether the country is configured is a database question.
    private static string? ReadCode(JsonElement body, string field, int length, List<FieldError> errors)
    {
        if (!TryGetMember(body, field, JsonValueKind.String, "a string", errors, out var element))
        {
            return null;
        }

        var value = element.GetString()!;
        if (value.Length != length || !value.All(char.IsAsciiLetterUpper))
        {
            errors.Add(new FieldError(field, $"Must be {length} upper-case letters."));
            return null;
        }

        return value;
    }

    private static decimal? ReadAmount(JsonElement body, List<FieldError> errors)
    {
        const string field = "estimatedDamageAmount";
        if (!TryGetMember(body, field, JsonValueKind.Number, "a number", errors, out var element))
        {
            return null;
        }

        // TryGetDecimal is false for values beyond decimal (for example 1e400): a field error, never a 500 (BL-25).
        if (!element.TryGetDecimal(out var value) || value < MinAmount || value > MaxAmount || DecimalPlaces(value) > 2)
        {
            errors.Add(new FieldError(field, $"Must be between {MinAmount} and {MaxAmount} with at most 2 decimal places."));
            return null;
        }

        return value;
    }

    // Decimal places ignoring trailing zeros: 4200.500 has 1, 4200.505 has 3 (BL-25).
    private static int DecimalPlaces(decimal value) => (decimal.GetBits(value / 1.000000000000000000000000000000000m)[3] >> 16) & 0xFF;

    private static T? ReadEnum<T>(JsonElement body, string field, bool required, List<FieldError> errors)
        where T : struct, Enum
    {
        if (!TryGetMember(body, field, JsonValueKind.String, "a string", errors, out var element, required))
        {
            return null;
        }

        return TryParseEnum<T>(element.GetString()!, out var value)
            ? value
            : AddError<T>(errors, field, $"Must be one of: {string.Join(", ", Enum.GetNames<T>())} (case-sensitive).");
    }

    // Enum.TryParse would accept numbers ("1") and ignore case by option; the contract is the exact name only (BL-20).
    private static bool TryParseEnum<T>(string text, out T value)
        where T : struct, Enum
    {
        value = default;
        return Enum.GetNames<T>().Contains(text, StringComparer.Ordinal) && Enum.TryParse(text, ignoreCase: false, out value);
    }

    private static T? AddError<T>(List<FieldError> errors, string field, string message)
        where T : struct
    {
        errors.Add(new FieldError(field, message));
        return null;
    }

    private static DateOnly? ReadIncidentDate(JsonElement body, DateOnly todayUtc, List<FieldError> errors)
    {
        const string field = "incidentDate";
        if (!TryGetMember(body, field, JsonValueKind.String, "a string", errors, out var element))
        {
            return null;
        }

        if (!DateOnly.TryParseExact(element.GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            errors.Add(new FieldError(field, "Must be a date in the format yyyy-MM-dd."));
            return null;
        }

        if (date > todayUtc || date < todayUtc.AddYears(-3))
        {
            errors.Add(new FieldError(field, "Must not be in the future and not more than 3 years in the past."));
            return null;
        }

        return date;
    }

    private static bool ReadIsEmergency(JsonElement body, List<FieldError> errors)
    {
        if (!body.TryGetProperty("isEmergency", out var element) || element.ValueKind == JsonValueKind.Null)
        {
            return false;
        }

        if (element.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            return element.GetBoolean();
        }

        errors.Add(new FieldError("isEmergency", "Must be a boolean."));
        return false;
    }

    private static List<DocumentType> ReadDocuments(JsonElement body, List<FieldError> errors)
    {
        var documents = new List<DocumentType>();
        if (!body.TryGetProperty("documents", out var element) || element.ValueKind == JsonValueKind.Null)
        {
            return documents;
        }

        if (element.ValueKind != JsonValueKind.Array)
        {
            errors.Add(new FieldError("documents", "Must be an array."));
            return documents;
        }

        if (element.GetArrayLength() > MaxDocuments)
        {
            errors.Add(new FieldError("documents", $"At most {MaxDocuments} documents are allowed."));
            return documents;
        }

        var index = 0;
        foreach (var entry in element.EnumerateArray())
        {
            if (entry.ValueKind == JsonValueKind.String && TryGetText(entry, out var text) && TryParseEnum<DocumentType>(text, out var type))
            {
                documents.Add(type);
            }
            else
            {
                errors.Add(new FieldError($"documents[{index}]", $"Must be one of: {string.Join(", ", Enum.GetNames<DocumentType>())} (case-sensitive)."));
            }

            index++;
        }

        return documents;
    }

    /// <summary>Finds a member of the right JSON type; a missing or null member is "required", a wrong type is reported once.</summary>
    private static bool TryGetMember(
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
    private static bool TryGetText(JsonElement element, out string text)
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
