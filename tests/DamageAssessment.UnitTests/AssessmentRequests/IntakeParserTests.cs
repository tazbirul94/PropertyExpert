using System.Text.Json;
using DamageAssessment.Application.AssessmentRequests.Validation;
using DamageAssessment.Application.AssessmentRequests;
using DamageAssessment.Application.Common;
using DamageAssessment.Application.Corporations;
using DamageAssessment.Domain.AssessmentRequests;

namespace DamageAssessment.UnitTests.AssessmentRequests;

[TestFixture]
public class IntakeParserTests
{
    private static readonly DateOnly Today = new(2026, 12, 1);

    private static (ParsedIntake Parsed, List<FieldError> Errors) Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var errors = new List<FieldError>();
        var parsed = IntakeParser.Parse(document.RootElement, Today, errors);
        return (parsed, errors);
    }

    /// <summary>A valid body with the given members replaced (null removes a member, a raw JSON string sets it).</summary>
    private static string Body(params (string Name, string? RawJson)[] overrides)
    {
        var members = new Dictionary<string, string?>
        {
            ["externalOrderId"] = "\"ORD-2026-001\"",
            ["countryCode"] = "\"DE\"",
            ["currency"] = "\"EUR\"",
            ["estimatedDamageAmount"] = "4200.50",
            ["damageType"] = "\"Water\"",
            ["incidentDate"] = "\"2026-11-18\"",
        };
        foreach (var (name, raw) in overrides)
        {
            members[name] = raw;
        }

        return "{" + string.Join(",", members.Where(m => m.Value is not null).Select(m => $"\"{m.Key}\":{m.Value}")) + "}";
    }

    private static string[] FieldsWithErrors(string json) => [.. Parse(json).Errors.Select(e => e.Field)];

    [Test, Property("Rule", "BL-20")]
    public void ValidBody_ParsesWithoutErrors_AndAppliesDefaults()
    {
        var (parsed, errors) = Parse(Body());

        Assert.That(errors, Is.Empty);
        Assert.That(parsed.ExternalOrderId, Is.EqualTo("ORD-2026-001"));
        Assert.That(parsed.CountryCode, Is.EqualTo("DE"));
        Assert.That(parsed.Currency, Is.EqualTo("EUR"));
        Assert.That(parsed.EstimatedDamageAmount, Is.EqualTo(4200.50m));
        Assert.That(parsed.DamageType, Is.EqualTo(DamageType.Water));
        Assert.That(parsed.IncidentDate, Is.EqualTo(new DateOnly(2026, 11, 18)));
        Assert.That(parsed.IsEmergency, Is.False, "missing isEmergency defaults to false (BL-41)");
        Assert.That(parsed.Documents, Is.Empty, "missing documents default to empty (BL-41)");
    }

    [TestCase("externalOrderId")]
    [TestCase("countryCode")]
    [TestCase("currency")]
    [TestCase("estimatedDamageAmount")]
    [TestCase("damageType")]
    [TestCase("incidentDate")]
    [Property("Rule", "BL-22")]
    public void RequiredField_MissingOrNull_FailsAsMissing(string field)
    {
        Assert.That(FieldsWithErrors(Body((field, null))), Is.EqualTo(new[] { field }));
        Assert.That(FieldsWithErrors(Body((field, "null"))), Is.EqualTo(new[] { field }));
    }

    [Test, Property("Rule", "BL-22")]
    public void OptionalFields_Null_TakeTheirDefaults()
    {
        var (parsed, errors) = Parse(Body(("isEmergency", "null"), ("documents", "null")));

        Assert.That(errors, Is.Empty);
        Assert.That(parsed.IsEmergency, Is.False);
        Assert.That(parsed.Documents, Is.Empty);
    }

    [Test, Property("Rule", "BL-22")]
    public void UnknownFields_AreIgnored()
    {
        var (_, errors) = Parse(Body(("somethingElse", "{\"a\":1}"), ("status", "\"Completed\"")));

        Assert.That(errors, Is.Empty);
    }

    [Test, Property("Rule", "BL-20")]
    public void SeveralFailingFields_AreAllReportedTogether()
    {
        var fields = FieldsWithErrors(Body(
            ("externalOrderId", "\"   \""),
            ("estimatedDamageAmount", "-5"),
            ("damageType", "\"Flood\""),
            ("incidentDate", "\"2020-01-01\""),
            ("documents", "[\"Invoice\",\"Nope\"]")));

        Assert.That(fields, Is.EquivalentTo(new[] { "externalOrderId", "estimatedDamageAmount", "damageType", "incidentDate", "documents[1]" }));
    }

    [TestCase("estimatedDamageAmount", "\"4200.50\"")]
    [TestCase("estimatedDamageAmount", "true")]
    [TestCase("externalOrderId", "42")]
    [TestCase("countryCode", "1")]
    [TestCase("currency", "[]")]
    [TestCase("damageType", "1")]
    [TestCase("incidentDate", "20261118")]
    [TestCase("isEmergency", "\"true\"")]
    [TestCase("isEmergency", "1")]
    [TestCase("documents", "\"Invoice\"")]
    [TestCase("documents", "{}")]
    [Property("Rule", "BL-21")]
    public void WrongValueType_IsAFieldError_NotAnException(string field, string rawJson)
    {
        Assert.That(FieldsWithErrors(Body((field, rawJson))), Is.EqualTo(new[] { field }));
    }

    [Test, Property("Rule", "FR-04")]
    public void ExternalOrderId_IsTrimmed_AndLimitedToSixtyFourCharacters()
    {
        Assert.That(Parse(Body(("externalOrderId", "\"  ORD-1  \""))).Parsed.ExternalOrderId, Is.EqualTo("ORD-1"));
        Assert.That(FieldsWithErrors(Body(("externalOrderId", $"\"{new string('x', 64)}\""))), Is.Empty);
        Assert.That(FieldsWithErrors(Body(("externalOrderId", $"\"{new string('x', 65)}\""))), Is.EqualTo(new[] { "externalOrderId" }));
        Assert.That(FieldsWithErrors(Body(("externalOrderId", $"\"  {new string('x', 64)}  \""))), Is.Empty, "the limit applies after trimming");
        Assert.That(FieldsWithErrors(Body(("externalOrderId", "\"\""))), Is.EqualTo(new[] { "externalOrderId" }));
    }

    [TestCase("A\\u0000B")]
    [TestCase("tab\\there")]
    [TestCase("A\\ud800B")]
    [Property("Rule", "BL-28")]
    public void ExternalOrderId_WithControlCharactersOrBrokenUnicode_IsAFieldError(string escapedValue)
    {
        Assert.That(FieldsWithErrors(Body(("externalOrderId", $"\"{escapedValue}\""))), Is.EqualTo(new[] { "externalOrderId" }));
    }

    [TestCase("4200.5", 4200.5)]
    [TestCase("4200.50", 4200.5)]
    [TestCase("4200.500", 4200.5)]
    [TestCase("0.01", 0.01)]
    [TestCase("1e3", 1000)]
    [TestCase("1.5E2", 150)]
    [Property("Rule", "BL-25")]
    public void Amount_AcceptsTrailingZerosAndExactExponentNotation(string raw, double expected)
    {
        var (parsed, errors) = Parse(Body(("estimatedDamageAmount", raw)));

        Assert.That(errors, Is.Empty);
        Assert.That(parsed.EstimatedDamageAmount, Is.EqualTo((decimal)expected));
    }

    [Test, Property("Rule", "BL-25")]
    public void Amount_AtTheUpperLimit_IsAccepted()
    {
        Assert.That(FieldsWithErrors(Body(("estimatedDamageAmount", "9999999999999999.99"))), Is.Empty);
    }

    [TestCase("4200.505")]
    [TestCase("0.009")]
    [TestCase("0")]
    [TestCase("0.00")]
    [TestCase("-1")]
    [TestCase("10000000000000000")]
    [TestCase("10000000000000000.00")]
    [TestCase("1e400")]
    [TestCase("1e-3")]
    [TestCase("123456789012345678901234567890123")]
    [Property("Rule", "BL-25")]
    public void Amount_OutsideTheLimitsOrWithTooManyDecimals_IsAFieldError(string raw)
    {
        Assert.That(FieldsWithErrors(Body(("estimatedDamageAmount", raw))), Is.EqualTo(new[] { "estimatedDamageAmount" }));
    }

    [TestCase("Water", true)]
    [TestCase("Fire", true)]
    [TestCase("Storm", true)]
    [TestCase("Glass", true)]
    [TestCase("Other", true)]
    [TestCase("water", false)]
    [TestCase("WATER", false)]
    [TestCase("1", false)]
    [TestCase("Water ", false)]
    [TestCase("", false)]
    [Property("Rule", "BL-20")]
    public void DamageType_IsExactAndCaseSensitive(string value, bool valid)
    {
        Assert.That(FieldsWithErrors(Body(("damageType", $"\"{value}\""))), valid ? Is.Empty : Is.EqualTo(new[] { "damageType" }));
    }

    [TestCase("2026-12-01", true)]
    [TestCase("2023-12-01", true)]
    [TestCase("2023-11-30", false)]
    [TestCase("2026-12-02", false)]
    [TestCase("2026-11-18T00:00:00", false)]
    [TestCase("2026-11-18T00:00:00Z", false)]
    [TestCase("18/11/2026", false)]
    [TestCase("2026-1-5", false)]
    [TestCase("2026-02-30", false)]
    [TestCase("", false)]
    [Property("Rule", "BL-23"), Property("Rule", "BL-26")]
    public void IncidentDate_MustBeExactIsoDate_WithinThreeYearsUpToToday(string value, bool valid)
    {
        Assert.That(FieldsWithErrors(Body(("incidentDate", $"\"{value}\""))), valid ? Is.Empty : Is.EqualTo(new[] { "incidentDate" }));
    }

    [Test, Property("Rule", "BL-60")]
    public void Documents_AllowDuplicates_UpToTwentyEntries()
    {
        var twenty = "[" + string.Join(",", Enumerable.Repeat("\"Other\"", 20)) + "]";
        var twentyOne = "[" + string.Join(",", Enumerable.Repeat("\"Other\"", 21)) + "]";

        var (parsed, errors) = Parse(Body(("documents", twenty)));

        Assert.That(errors, Is.Empty);
        Assert.That(parsed.Documents, Has.Count.EqualTo(20));
        Assert.That(FieldsWithErrors(Body(("documents", twentyOne))), Is.EqualTo(new[] { "documents" }));
    }

    [Test, Property("Rule", "BL-27")]
    public void DocumentEntries_ThatAreNullWrongTypeOrNotAllowed_AreReportedByIndex()
    {
        var fields = FieldsWithErrors(Body(("documents", "[\"Invoice\",null,5,\"invoice\",\"DamagePhoto\"]")));

        Assert.That(fields, Is.EqualTo(new[] { "documents[1]", "documents[2]", "documents[3]" }));
    }

    [Test, Property("Rule", "BL-20")]
    public void CountryAndCurrency_AreCheckedForFormat_BeforeAnyConfigurationLookup()
    {
        Assert.That(FieldsWithErrors(Body(("countryCode", "\"de\""))), Is.EqualTo(new[] { "countryCode" }));
        Assert.That(FieldsWithErrors(Body(("countryCode", "\"DEU\""))), Is.EqualTo(new[] { "countryCode" }));
        Assert.That(FieldsWithErrors(Body(("currency", "\"eur\""))), Is.EqualTo(new[] { "currency" }));
        Assert.That(FieldsWithErrors(Body(("currency", "\"EU\""))), Is.EqualTo(new[] { "currency" }));
    }

    [Test, Property("Rule", "BL-24")]
    public void CurrencyOfTheCountry_IsCheckedOnlyWhenTheCountryIsConfigured()
    {
        var (parsed, _) = Parse(Body(("currency", "\"USD\"")));
        var germany = new CountryRouting("DE", "EUR", AssessmentRequestTestData.Configuration);

        var withCountry = new List<FieldError>();
        IntakeParser.ValidateCountry(parsed, germany, withCountry);
        var withoutCountry = new List<FieldError>();
        IntakeParser.ValidateCountry(parsed, null, withoutCountry);

        Assert.That(withCountry.Select(e => e.Field), Is.EqualTo(new[] { "currency" }));
        Assert.That(withoutCountry.Select(e => e.Field), Is.EqualTo(new[] { "countryCode" }), "one root cause, one error (BL-24)");
    }

    [Test, Property("Rule", "BL-24")]
    public void MatchingCurrencyAndConfiguredCountry_AddNoErrors()
    {
        var (parsed, _) = Parse(Body());
        var errors = new List<FieldError>();

        IntakeParser.ValidateCountry(
            parsed, new CountryRouting("DE", "EUR", AssessmentRequestTestData.Configuration), errors);

        Assert.That(errors, Is.Empty);
    }
}
