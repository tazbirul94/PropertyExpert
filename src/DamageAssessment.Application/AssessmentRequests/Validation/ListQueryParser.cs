using System.Globalization;
using System.Text.RegularExpressions;
using DamageAssessment.Application.Common;
using DamageAssessment.Domain.AssessmentRequests;

namespace DamageAssessment.Application.AssessmentRequests.Validation;

/// <summary>Validates the query string of the list endpoint (BL-83). Every failing parameter is reported, not just the first.</summary>
public static partial class ListQueryParser
{
    public const int DefaultPageSize = 50;
    public const int MaxPageSize = 100;

    // The offset is mandatory: a time without one has no single meaning, and DateTimeOffset.TryParse would silently take the server's zone.
    [GeneratedRegex(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}(:\d{2}(\.\d{1,7})?)?(Z|[+-]\d{2}:\d{2})$")]
    private static partial Regex IsoWithOffset();

    [GeneratedRegex("^[A-Z]{2}$")]
    private static partial Regex CountryCodeShape();

    /// <summary>Returns the filter, or null with the reasons added to <paramref name="errors"/>.</summary>
    public static RequestFilter? Parse(ListRequestsQuery query, List<FieldError> errors)
    {
        var before = errors.Count;
        // Every parameter goes through the same gate first (absent, once, never empty), then its own format check. Both always run for
        // every parameter, so one response lists all problems.
        var status = ReadEnum<AssessmentStatus>(Single(query.Status, "status", errors), "status", errors);
        var route = ReadEnum<ReviewRoute>(Single(query.Route, "route", errors), "route", errors);
        var country = ReadCountry(Single(query.CountryCode, "countryCode", errors), errors);
        var from = ReadTime(Single(query.CreatedFrom, "createdFrom", errors), "createdFrom", errors);
        var to = ReadTime(Single(query.CreatedTo, "createdTo", errors), "createdTo", errors);
        var pageSize = ReadPageSize(Single(query.PageSize, "pageSize", errors), errors);
        var after = ReadCursor(Single(query.Cursor, "cursor", errors), errors);

        return errors.Count > before ? null : new RequestFilter(status, route, country, from, to, pageSize, after);
    }

    /// <summary>
    /// The one value of a parameter, or null when it is absent or unusable, in which case the reason is added. A parameter that is present
    /// must be given exactly once and must not be empty: silently using the first of two values, or ignoring an empty one, would hide a
    /// client bug behind a result that looks right.
    /// </summary>
    private static string? Single(IReadOnlyList<string>? values, string field, List<FieldError> errors)
    {
        if (values is null or { Count: 0 })
        {
            return null;
        }

        if (values.Count > 1)
        {
            errors.Add(new FieldError(field, "Give this parameter at most once."));
            return null;
        }

        if (values[0].Length == 0)
        {
            errors.Add(new FieldError(field, "Must not be empty: omit the parameter instead."));
            return null;
        }

        return values[0];
    }

    private static T? ReadEnum<T>(string? text, string field, List<FieldError> errors)
        where T : struct, Enum
    {
        if (text is null)
        {
            return null;
        }

        if (JsonFields.TryParseEnum<T>(text, out var value))
        {
            return value;
        }

        errors.Add(new FieldError(field, $"Must be one of: {string.Join(", ", Enum.GetNames<T>())} (case-sensitive)."));
        return null;
    }

    private static string? ReadCountry(string? text, List<FieldError> errors)
    {
        if (text is null || CountryCodeShape().IsMatch(text))
        {
            return text;
        }

        errors.Add(new FieldError("countryCode", "Must be two upper-case letters, for example DE."));
        return null;
    }

    private static DateTimeOffset? ReadTime(string? text, string field, List<FieldError> errors)
    {
        if (text is null)
        {
            return null;
        }

        if (IsoWithOffset().IsMatch(text)
            && DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var value))
        {
            return value.ToUniversalTime();
        }

        errors.Add(new FieldError(field, "Must be an ISO 8601 time with Z or an offset, for example 2026-12-01T10:00:00Z."));
        return null;
    }

    private static int ReadPageSize(string? text, List<FieldError> errors)
    {
        if (text is null)
        {
            return DefaultPageSize;
        }

        if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var size) && size is >= 1 and <= MaxPageSize)
        {
            return size;
        }

        errors.Add(new FieldError("pageSize", $"Must be a whole number from 1 to {MaxPageSize}."));
        return DefaultPageSize;
    }

    private static PageCursor? ReadCursor(string? text, List<FieldError> errors)
    {
        if (text is null)
        {
            return null;
        }

        if (PageCursor.TryDecode(text, out var cursor))
        {
            return cursor;
        }

        errors.Add(new FieldError("cursor", "Not a valid cursor. Use the nextCursor of a previous page unchanged."));
        return null;
    }
}
