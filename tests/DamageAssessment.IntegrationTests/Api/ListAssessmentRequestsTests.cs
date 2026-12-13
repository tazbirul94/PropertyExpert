using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace DamageAssessment.IntegrationTests;

/// <summary>Filters, tenant scope and response shape of the list endpoint (BL-81..BL-83). Paging itself: <see cref="PaginationTests"/>.</summary>
[TestFixture]
public sealed class ListAssessmentRequestsTests : ApiTestFixtureBase
{
    private async Task<JsonElement> ListOkAsync(string? apiKey, string query = "")
    {
        var response = await IntakeRequests.ListAsync(Client, apiKey, query);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static string[] OrderIds(JsonElement page) =>
        [.. page.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("externalOrderId").GetString()!)];

    private async Task CreateAsync(string orderId, string apiKey = SeededCorporations.ApiKeyA, string country = "DE", params string[] documents)
    {
        var body = IntakeRequests.Valid();
        body["externalOrderId"] = orderId;
        body["countryCode"] = country;
        body["currency"] = country == "DE" ? "EUR" : "AUD";
        body["documents"] = IntakeRequests.Documents(documents);
        var response = await IntakeRequests.PostAsync(Client, apiKey, body);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), await response.Content.ReadAsStringAsync());
        Factory.Clock.Advance(TimeSpan.FromMinutes(1));
    }

    [Test, Property("Rule", "BL-82")]
    public async Task EmptyList_HasNoItems_AndANullNextCursor()
    {
        var page = await ListOkAsync(SeededCorporations.ApiKeyA);

        Assert.That(page.GetProperty("items").GetArrayLength(), Is.EqualTo(0));
        Assert.That(page.GetProperty("nextCursor").ValueKind, Is.EqualTo(JsonValueKind.Null), "present and null, not omitted");
    }

    [Test, Property("Rule", "BL-81"), Property("Rule", "BL-86")]
    public async Task List_IsNewestFirst_AndItemsHaveTheSingleRequestShape()
    {
        await CreateAsync("ORD-1", documents: ["DamagePhoto", "Invoice"]);
        await CreateAsync("ORD-2");
        await CreateAsync("ORD-3");

        var page = await ListOkAsync(SeededCorporations.ApiKeyA);

        Assert.That(OrderIds(page), Is.EqualTo(new[] { "ORD-3", "ORD-2", "ORD-1" }));
        var first = page.GetProperty("items")[2];
        Assert.That(
            first.EnumerateObject().Select(p => p.Name),
            Is.EquivalentTo(new[]
            {
                "id", "externalOrderId", "status", "route", "routingReason", "missingDocuments", "documents", "createdAtUtc", "updatedAtUtc",
            }));
        Assert.That(first.GetProperty("documents").EnumerateArray().Select(d => d.GetString()), Is.EqualTo(new[] { "DamagePhoto", "Invoice" }));
        var second = page.GetProperty("items")[1];
        Assert.That(second.GetProperty("missingDocuments").GetArrayLength(), Is.GreaterThan(0), "ManualReview lists what is missing");
        Assert.That(first.GetProperty("createdAtUtc").GetString(), Does.EndWith("Z"));
    }

    [Test, Property("Rule", "BL-03"), Property("Rule", "BL-81")]
    public async Task List_NeverShowsAnotherCorporationsRequests()
    {
        await CreateAsync("ORD-A1", SeededCorporations.ApiKeyA);
        await CreateAsync("ORD-B1", SeededCorporations.ApiKeyB);
        await CreateAsync("ORD-A2", SeededCorporations.ApiKeyA);

        Assert.That(OrderIds(await ListOkAsync(SeededCorporations.ApiKeyA)), Is.EqualTo(new[] { "ORD-A2", "ORD-A1" }));
        Assert.That(OrderIds(await ListOkAsync(SeededCorporations.ApiKeyB)), Is.EqualTo(new[] { "ORD-B1" }));
    }

    [Test, Property("Rule", "BL-03"), Property("Rule", "BL-82")]
    public async Task OtherTenantsCursor_DoesNotLeakItsRequests()
    {
        await CreateAsync("ORD-B1", SeededCorporations.ApiKeyB);
        await CreateAsync("ORD-B2", SeededCorporations.ApiKeyB);
        await CreateAsync("ORD-A1", SeededCorporations.ApiKeyA);
        var cursorOfB = (await ListOkAsync(SeededCorporations.ApiKeyB, "pageSize=1")).GetProperty("nextCursor").GetString()!;

        var asA = await ListOkAsync(SeededCorporations.ApiKeyA, $"cursor={cursorOfB}");

        Assert.That(OrderIds(asA), Is.Empty, "A's only request is newer than B's cursor; nothing of B's appears either");
    }

    [Test, Property("Rule", "BL-02")]
    public async Task WithoutOrWithWrongKey_Is401()
    {
        Assert.That((await IntakeRequests.ListAsync(Client, null)).StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That((await IntakeRequests.ListAsync(Client, "wrong")).StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test, Property("Rule", "BL-81")]
    public async Task Filters_Status_Route_Country_AreExactMatches_AndCombine()
    {
        await CreateAsync("ORD-DE-OPEN", country: "DE", documents: ["DamagePhoto", "Invoice"]);
        await CreateAsync("ORD-DE-WAIT", country: "DE");
        await CreateAsync("ORD-AU-OPEN", country: "AU", documents: ["DamagePhoto", "Invoice"]);

        Assert.That(OrderIds(await ListOkAsync(SeededCorporations.ApiKeyA, "status=Open")), Is.EqualTo(new[] { "ORD-AU-OPEN", "ORD-DE-OPEN" }));
        Assert.That(OrderIds(await ListOkAsync(SeededCorporations.ApiKeyA, "status=AwaitingDocuments")), Is.EqualTo(new[] { "ORD-DE-WAIT" }));
        Assert.That(OrderIds(await ListOkAsync(SeededCorporations.ApiKeyA, "route=ManualReview")), Is.EqualTo(new[] { "ORD-DE-WAIT" }));
        Assert.That(OrderIds(await ListOkAsync(SeededCorporations.ApiKeyA, "countryCode=AU")), Is.EqualTo(new[] { "ORD-AU-OPEN" }));
        Assert.That(OrderIds(await ListOkAsync(SeededCorporations.ApiKeyA, "countryCode=DE&status=Open")), Is.EqualTo(new[] { "ORD-DE-OPEN" }));
    }

    [Test, Property("Rule", "BL-83")]
    public async Task UnknownButWellFormedCountry_IsAnEmptyList_NotAnError()
    {
        await CreateAsync("ORD-1");

        var page = await ListOkAsync(SeededCorporations.ApiKeyA, "countryCode=ZZ");

        Assert.That(page.GetProperty("items").GetArrayLength(), Is.EqualTo(0));
    }

    [Test, Property("Rule", "BL-81"), Property("Rule", "BL-83")]
    public async Task Filter_ByStatus_FollowsALifecycleChange()
    {
        await CreateAsync("ORD-1", documents: ["DamagePhoto", "Invoice"]);
        var id = Guid.Parse((await ListOkAsync(SeededCorporations.ApiKeyA)).GetProperty("items")[0].GetProperty("id").GetString()!);
        var started = await LifecycleRequests.TransitionAsync(Client, SeededCorporations.ApiKeyA, id, "\"1\"", "Start");
        Assert.That(started.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        Assert.That(OrderIds(await ListOkAsync(SeededCorporations.ApiKeyA, "status=Open")), Is.Empty);
        Assert.That(OrderIds(await ListOkAsync(SeededCorporations.ApiKeyA, "status=InReview")), Is.EqualTo(new[] { "ORD-1" }));
    }

    [Test, Property("Rule", "BL-83")]
    public async Task CreatedFrom_IsInclusive_CreatedTo_IsExclusive()
    {
        // The shared test clock only moves forward, so the three times are relative to its value now (CreateAsync advances one minute).
        var t0 = Factory.Clock.GetUtcNow();
        await CreateAsync("ORD-T0");
        await CreateAsync("ORD-T1");
        await CreateAsync("ORD-T2");
        string Iso(int minutes, string fraction = "") => t0.AddMinutes(minutes).ToString("yyyy-MM-dd'T'HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture) + fraction + "Z";

        Assert.That(OrderIds(await ListOkAsync(SeededCorporations.ApiKeyA, $"createdFrom={Iso(1)}")), Is.EqualTo(new[] { "ORD-T2", "ORD-T1" }));
        Assert.That(OrderIds(await ListOkAsync(SeededCorporations.ApiKeyA, $"createdTo={Iso(1)}")), Is.EqualTo(new[] { "ORD-T0" }));
        Assert.That(OrderIds(await ListOkAsync(SeededCorporations.ApiKeyA, $"createdFrom={Iso(1)}&createdTo={Iso(2)}")), Is.EqualTo(new[] { "ORD-T1" }));
        Assert.That(OrderIds(await ListOkAsync(SeededCorporations.ApiKeyA, $"createdFrom={Iso(1, ".000001")}&createdTo={Iso(2)}")), Is.Empty);
    }

    [Test, Property("Rule", "BL-83")]
    public async Task Times_WithAnOffset_AreNormalisedToUtc()
    {
        var t0 = Factory.Clock.GetUtcNow();
        await CreateAsync("ORD-T0");
        await CreateAsync("ORD-T1");

        // The same instant as t0 + 1 minute, written two hours ahead. %2B is the URL encoding of "+".
        var local = t0.AddMinutes(1).ToOffset(TimeSpan.FromHours(2)).ToString("yyyy-MM-dd'T'HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture);
        var page = await ListOkAsync(SeededCorporations.ApiKeyA, $"createdFrom={local}%2B02:00");

        Assert.That(OrderIds(page), Is.EqualTo(new[] { "ORD-T1" }));
    }

    [Test, Property("Rule", "BL-83"), Property("Rule", "BL-82"), Property("Rule", "BL-88")]
    public async Task InvalidParameters_Are400_InvalidFilter_ListingEveryFailure()
    {
        var response = await IntakeRequests.ListAsync(Client, SeededCorporations.ApiKeyA, "status=open&route=x&countryCode=de&createdFrom=nope&createdTo=2026-12-01&pageSize=0&cursor=%21");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(response.Content.Headers.ContentType?.MediaType, Is.EqualTo("application/problem+json"));
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(problem.GetProperty("code").GetString(), Is.EqualTo("invalid_filter"));
        Assert.That(problem.GetProperty("traceId").GetString(), Is.Not.Empty);
        Assert.That(
            problem.GetProperty("errors").EnumerateArray().Select(e => e.GetProperty("field").GetString()),
            Is.EquivalentTo(new[] { "status", "route", "countryCode", "createdFrom", "createdTo", "pageSize", "cursor" }));
    }

    [TestCase("pageSize=101")]
    [TestCase("pageSize=0")]
    [TestCase("pageSize=-5")]
    [TestCase("pageSize=ten")]
    [TestCase("createdFrom=2026-12-01T12:00:00")]
    [Test, Property("Rule", "BL-83")]
    public async Task OutOfRangeOrAmbiguousParameters_Are400(string query)
    {
        var response = await IntakeRequests.ListAsync(Client, SeededCorporations.ApiKeyA, query);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That((await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString(), Is.EqualTo("invalid_filter"));
    }

    [Test, Property("Rule", "BL-83")]
    public async Task PageSize_OneAndHundred_AreAccepted()
    {
        await CreateAsync("ORD-1");
        await CreateAsync("ORD-2");

        Assert.That(OrderIds(await ListOkAsync(SeededCorporations.ApiKeyA, "pageSize=1")), Has.Length.EqualTo(1));
        Assert.That(OrderIds(await ListOkAsync(SeededCorporations.ApiKeyA, "pageSize=100")), Has.Length.EqualTo(2));
    }

    private async Task<string[]> FailingFieldsAsync(string query)
    {
        var response = await IntakeRequests.ListAsync(Client, SeededCorporations.ApiKeyA, query);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), query);
        Assert.That(response.Content.Headers.ContentType?.MediaType, Is.EqualTo("application/problem+json"));
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(problem.GetProperty("code").GetString(), Is.EqualTo("invalid_filter"), query);
        Assert.That(problem.GetProperty("traceId").GetString(), Is.Not.Empty);
        return [.. problem.GetProperty("errors").EnumerateArray().Select(e => e.GetProperty("field").GetString()!)];
    }

    [TestCase("status")]
    [TestCase("route")]
    [TestCase("countryCode")]
    [TestCase("createdFrom")]
    [TestCase("createdTo")]
    [TestCase("pageSize")]
    [TestCase("cursor")]
    [Test, Property("Rule", "BL-83"), Property("Rule", "BL-88")]
    public async Task EmptyParameter_Is400_InvalidFilter_NamingThatParameter(string name)
    {
        Assert.That(await FailingFieldsAsync($"{name}="), Is.EqualTo(new[] { name }), "name= with an empty value");
        Assert.That(await FailingFieldsAsync(name), Is.EqualTo(new[] { name }), "the bare name, no equals sign");
    }

    [TestCase("status=Open&status=Open")]
    [TestCase("route=ManualReview&route=AutomaticReview")]
    [TestCase("countryCode=DE&countryCode=AU")]
    [TestCase("createdFrom=2026-12-01T10:00:00Z&createdFrom=2026-12-01T11:00:00Z")]
    [TestCase("createdTo=2026-12-01T10:00:00Z&createdTo=2026-12-01T11:00:00Z")]
    [TestCase("pageSize=5&pageSize=5")]
    [TestCase("cursor=MzE1NTM3ODk3NjAwMDAwMDAwMC4wMDAwMDAwMC0wMDAwLTAwMDAtMDAwMC0wMDAwMDAwMDAwMDA&cursor=MzE1NTM3ODk3NjAwMDAwMDAwMC4wMDAwMDAwMC0wMDAwLTAwMDAtMDAwMC0wMDAwMDAwMDAwMDA")]
    [Test, Property("Rule", "BL-83"), Property("Rule", "BL-88")]
    public async Task RepeatedParameter_Is400_EvenWhenEveryValueIsValid(string query)
    {
        var name = query[..query.IndexOf('=')];

        Assert.That(await FailingFieldsAsync(query), Is.EqualTo(new[] { name }));
    }

    [Test, Property("Rule", "BL-83"), Property("Rule", "BL-88")]
    public async Task EmptyRepeatedAndInvalidParameters_AreAllReportedTogether_OncePerParameter()
    {
        // status twice, route empty, countryCode lower-case, createdFrom twice, createdTo fine, pageSize empty, cursor garbage, one empty extra value.
        var fields = await FailingFieldsAsync(
            "status=Open&status=Open&route=&countryCode=de&createdFrom=2026-12-01T10:00:00Z&createdFrom=2026-12-01T11:00:00Z" +
            "&createdTo=2026-12-01T12:00:00Z&pageSize=&cursor=%21&cursor=");

        Assert.That(fields, Is.EquivalentTo(new[] { "status", "route", "countryCode", "createdFrom", "pageSize", "cursor" }));
    }

    [Test, Property("Rule", "BL-83")]
    public async Task UnsupportedParameters_AreIgnored_EvenWhenEmptyOrRepeated()
    {
        await CreateAsync("ORD-1");

        var page = await ListOkAsync(SeededCorporations.ApiKeyA, "foo=&foo=1&sort=asc");

        Assert.That(OrderIds(page), Is.EqualTo(new[] { "ORD-1" }));
    }

    [Test, Property("Rule", "BL-83")]
    public async Task ParameterNames_AreCaseInsensitive_LikeTheRestOfAspNetCore()
    {
        await CreateAsync("ORD-1");

        Assert.That(await FailingFieldsAsync("STATUS="), Is.EqualTo(new[] { "status" }));
        Assert.That(OrderIds(await ListOkAsync(SeededCorporations.ApiKeyA, "PageSize=1")), Has.Length.EqualTo(1));
    }
}
