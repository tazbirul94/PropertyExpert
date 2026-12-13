using DamageAssessment.Application.AssessmentRequests.Validation;
using DamageAssessment.Application.AssessmentRequests;
using DamageAssessment.Application.Common;
using DamageAssessment.Domain.AssessmentRequests;

namespace DamageAssessment.UnitTests.AssessmentRequests;

[TestFixture]
public class ListQueryParserTests
{
    private static (RequestFilter? Filter, List<FieldError> Errors) Parse(ListRequestsQuery query)
    {
        var errors = new List<FieldError>();
        var filter = ListQueryParser.Parse(query, errors);
        return (filter, errors);
    }

    private static readonly ListRequestsQuery None = new(null, null, null, null, null, null, null);

    [Test, Property("Rule", "BL-81"), Property("Rule", "BL-83")]
    public void NoParameters_UsesDefaults_PageSizeFifty()
    {
        var (filter, errors) = Parse(None);

        Assert.That(errors, Is.Empty);
        Assert.That(filter!.PageSize, Is.EqualTo(50));
        Assert.That(filter.Status, Is.Null);
        Assert.That(filter.After, Is.Null);
    }

    [TestCase("Open", AssessmentStatus.Open)]
    [TestCase("AwaitingDocuments", AssessmentStatus.AwaitingDocuments)]
    [Test, Property("Rule", "BL-83")]
    public void Status_ExactName_IsAccepted(string text, AssessmentStatus expected)
    {
        var (filter, errors) = Parse(None with { Status = [text] });

        Assert.That(errors, Is.Empty);
        Assert.That(filter!.Status, Is.EqualTo(expected));
    }

    [TestCase("open")]
    [TestCase("OPEN")]
    [TestCase("1")]
    [TestCase("Nope")]
    [TestCase(" Open")]
    [Test, Property("Rule", "BL-83")]
    public void Status_NotAnExactName_IsRejected(string text)
    {
        var (filter, errors) = Parse(None with { Status = [text] });

        Assert.That(filter, Is.Null);
        Assert.That(errors.Select(e => e.Field), Is.EqualTo(new[] { "status" }));
    }

    [TestCase("ManualReview")]
    [TestCase("AutomaticReview")]
    [Test, Property("Rule", "BL-83")]
    public void Route_ExactName_IsAccepted(string text)
    {
        var (filter, errors) = Parse(None with { Route = [text] });

        Assert.That(errors, Is.Empty);
        Assert.That(filter!.Route.ToString(), Is.EqualTo(text));
    }

    [TestCase("manualreview")]
    [TestCase("Auto")]
    [Test, Property("Rule", "BL-83")]
    public void Route_Invalid_IsRejected(string text)
    {
        var (_, errors) = Parse(None with { Route = [text] });

        Assert.That(errors.Select(e => e.Field), Is.EqualTo(new[] { "route" }));
    }

    [TestCase("DE")]
    [TestCase("ZZ")]
    [Test, Property("Rule", "BL-83")]
    public void CountryCode_TwoUpperCaseLetters_IsAccepted_EvenWhenUnknown(string text)
    {
        var (filter, errors) = Parse(None with { CountryCode = [text] });

        Assert.That(errors, Is.Empty);
        Assert.That(filter!.CountryCode, Is.EqualTo(text));
    }

    [TestCase("de")]
    [TestCase("D")]
    [TestCase("DEU")]
    [TestCase("D1")]
    [TestCase("ÄÖ")]
    [Test, Property("Rule", "BL-83")]
    public void CountryCode_NotTwoUpperCaseAsciiLetters_IsRejected(string text)
    {
        var (_, errors) = Parse(None with { CountryCode = [text] });

        Assert.That(errors.Select(e => e.Field), Is.EqualTo(new[] { "countryCode" }));
    }

    [TestCase("2026-12-01T10:00:00Z", "2026-12-01T10:00:00+00:00")]
    [TestCase("2026-12-01T12:00:00+02:00", "2026-12-01T10:00:00+00:00")]
    [TestCase("2026-12-01T10:00:00.123456Z", "2026-12-01T10:00:00.123456+00:00")]
    [TestCase("2026-12-01T10:00Z", "2026-12-01T10:00:00+00:00")]
    [Test, Property("Rule", "BL-83")]
    public void CreatedFrom_WithZOrOffset_IsNormalisedToUtc(string text, string expectedUtc)
    {
        var (filter, errors) = Parse(None with { CreatedFrom = [text] });

        Assert.That(errors, Is.Empty);
        Assert.That(filter!.CreatedFrom, Is.EqualTo(DateTimeOffset.Parse(expectedUtc, System.Globalization.CultureInfo.InvariantCulture)));
        Assert.That(filter.CreatedFrom!.Value.Offset, Is.EqualTo(TimeSpan.Zero));
    }

    [TestCase("2026-12-01T10:00:00")]
    [TestCase("2026-12-01")]
    [TestCase("yesterday")]
    [TestCase("2026-13-01T10:00:00Z")]
    [TestCase("1764583200")]
    [TestCase("2026-12-01 10:00:00Z")]
    [Test, Property("Rule", "BL-83")]
    public void CreatedTo_WithoutOffsetOrNotIso_IsRejected(string text)
    {
        var (_, errors) = Parse(None with { CreatedTo = [text] });

        Assert.That(errors.Select(e => e.Field), Is.EqualTo(new[] { "createdTo" }));
    }

    [TestCase("1", 1)]
    [TestCase("100", 100)]
    [TestCase("25", 25)]
    [Test, Property("Rule", "BL-83")]
    public void PageSize_WithinOneToHundred_IsAccepted(string text, int expected)
    {
        var (filter, errors) = Parse(None with { PageSize = [text] });

        Assert.That(errors, Is.Empty);
        Assert.That(filter!.PageSize, Is.EqualTo(expected));
    }

    [TestCase("0")]
    [TestCase("-1")]
    [TestCase("101")]
    [TestCase("abc")]
    [TestCase("1.5")]
    [TestCase("99999999999999999999")]
    [Test, Property("Rule", "BL-83"), Property("Rule", "BL-82")]
    public void PageSize_OutOfRangeOrNotAnInteger_IsRejected(string text)
    {
        var (_, errors) = Parse(None with { PageSize = [text] });

        Assert.That(errors.Select(e => e.Field), Is.EqualTo(new[] { "pageSize" }));
    }

    [Test, Property("Rule", "BL-82")]
    public void Cursor_RoundTrips()
    {
        var position = new PageCursor(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero).AddTicks(1234567), Guid.CreateVersion7());

        var (filter, errors) = Parse(None with { Cursor = [position.Encode()] });

        Assert.That(errors, Is.Empty);
        Assert.That(filter!.After, Is.EqualTo(position));
    }

    [Test, Property("Rule", "BL-82")]
    public void Cursor_IsUrlSafe()
    {
        var encoded = new PageCursor(DateTimeOffset.UnixEpoch.AddDays(20000), Guid.CreateVersion7()).Encode();

        Assert.That(encoded, Does.Match("^[A-Za-z0-9_-]+$"));
    }

    [TestCase("not-a-cursor!")]
    [TestCase("e30")] // "{}"
    [TestCase("MTIzLg")] // "123."
    [TestCase("YWJjLjAwMDAwMDAwLTAwMDAtMDAwMC0wMDAwLTAwMDAwMDAwMDAwMA")] // "abc.0000..."
    [TestCase("LTUuMDAwMDAwMDAtMDAwMC0wMDAwLTAwMDAtMDAwMDAwMDAwMDAw")] // negative ticks
    [TestCase("MzE1NTM3ODk3NjAwMDAwMDAwMC4wMDAwMDAwMC0wMDAwLTAwMDAtMDAwMC0wMDAwMDAwMDAwMDA")] // ticks beyond DateTime range
    [Test, Property("Rule", "BL-82")]
    public void Cursor_Garbage_IsRejected(string text)
    {
        var (filter, errors) = Parse(None with { Cursor = [text] });

        Assert.That(filter, Is.Null);
        Assert.That(errors.Select(e => e.Field), Is.EqualTo(new[] { "cursor" }));
    }

    [TestCase("status")]
    [TestCase("route")]
    [TestCase("countryCode")]
    [TestCase("createdFrom")]
    [TestCase("createdTo")]
    [TestCase("pageSize")]
    [TestCase("cursor")]
    [Test, Property("Rule", "BL-83")]
    public void EveryParameter_Empty_IsRejected_NotTreatedAsAbsent(string field)
    {
        var (filter, errors) = Parse(With(field, [""]));

        Assert.That(filter, Is.Null);
        Assert.That(errors.Select(e => e.Field), Is.EqualTo(new[] { field }));
    }

    [TestCase("status", "Open")]
    [TestCase("route", "ManualReview")]
    [TestCase("countryCode", "DE")]
    [TestCase("createdFrom", "2026-12-01T10:00:00Z")]
    [TestCase("createdTo", "2026-12-01T10:00:00Z")]
    [TestCase("pageSize", "10")]
    [TestCase("cursor", "MzE1NTM3ODk3NjAwMDAwMDAwMC4wMDAwMDAwMC0wMDAwLTAwMDAtMDAwMC0wMDAwMDAwMDAwMDA")]
    [Test, Property("Rule", "BL-83")]
    public void EveryParameter_Repeated_IsRejected_EvenWhenBothValuesAreValid(string field, string valid)
    {
        var (filter, errors) = Parse(With(field, [valid, valid]));

        Assert.That(filter, Is.Null);
        Assert.That(errors.Select(e => e.Field), Is.EqualTo(new[] { field }));
    }

    [Test, Property("Rule", "BL-83")]
    public void AbsentParameters_AreNullOrAnEmptyList()
    {
        var (filter, errors) = Parse(None with { Status = [] });

        Assert.That(errors, Is.Empty);
        Assert.That(filter!.Status, Is.Null);
    }

    [Test, Property("Rule", "BL-83")]
    public void EmptyAndRepeatedAndInvalid_AreAllReportedTogether_OneEntryPerParameter()
    {
        var query = new ListRequestsQuery(["Open", "Open"], [""], ["de"], ["2026-12-01T10:00:00Z", "2026-12-01T11:00:00Z"], null, [""], ["!"]);

        var (_, errors) = Parse(query);

        Assert.That(errors.Select(e => e.Field), Is.EquivalentTo(new[] { "status", "route", "countryCode", "createdFrom", "pageSize", "cursor" }));
    }

    private static ListRequestsQuery With(string field, string[] values) => field switch
    {
        "status" => None with { Status = values },
        "route" => None with { Route = values },
        "countryCode" => None with { CountryCode = values },
        "createdFrom" => None with { CreatedFrom = values },
        "createdTo" => None with { CreatedTo = values },
        "pageSize" => None with { PageSize = values },
        "cursor" => None with { Cursor = values },
        _ => throw new ArgumentOutOfRangeException(nameof(field)),
    };

    [Test, Property("Rule", "BL-83")]
    public void EveryFailingParameter_IsReportedTogether()
    {
        var (_, errors) = Parse(new ListRequestsQuery(["x"], ["y"], ["z"], ["q"], ["r"], ["0"], ["!"]));

        Assert.That(
            errors.Select(e => e.Field),
            Is.EquivalentTo(new[] { "status", "route", "countryCode", "createdFrom", "createdTo", "pageSize", "cursor" }));
    }
}
