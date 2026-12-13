using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace DamageAssessment.IntegrationTests;

/// <summary>Routing through the whole stack with the seeded configuration of corporations A and B (BL-30..BL-34, BL-50).</summary>
[TestFixture]
public sealed class RoutingIntakeTests : IDisposable
{
    private TestApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        _factory = new TestApiFactory();
        _client = _factory.CreateClient();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown() => Dispose();

    [SetUp]
    public Task SetUp() => PostgresFixture.ResetRequestsAsync();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private async Task<JsonElement> CreateAsync(string apiKey, Action<JsonObject> change)
    {
        var body = IntakeRequests.Valid();
        change(body);
        var response = await IntakeRequests.PostAsync(_client, apiKey, body);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static string[] Missing(JsonElement response) => [.. response.GetProperty("missingDocuments").EnumerateArray().Select(e => e.GetString()!)];

    [Test, Property("Rule", "BL-30")]
    public async Task Emergency_IsExpertReview_EvenWithAllDocuments()
    {
        var response = await CreateAsync(SeededCorporations.ApiKeyA, b => b["isEmergency"] = true);

        Assert.That(response.GetProperty("route").GetString(), Is.EqualTo("ExpertReview"));
        Assert.That(response.GetProperty("routingReason").GetString(), Is.EqualTo("Emergency"));
        Assert.That(response.GetProperty("status").GetString(), Is.EqualTo("Open"));
    }

    [TestCase(10_000.00, "ExpertReview", "AmountAtOrAboveThreshold")]
    [TestCase(10_000.01, "ExpertReview", "AmountAtOrAboveThreshold")]
    [TestCase(9_999.99, "AutomaticReview", "RequiredDocumentsPresent")]
    [Property("Rule", "BL-30")]
    public async Task Threshold_IsInclusive_ForCorporationAInGermany(double amount, string route, string reason)
    {
        var response = await CreateAsync(SeededCorporations.ApiKeyA, b => b["estimatedDamageAmount"] = (decimal)amount);

        Assert.That(response.GetProperty("route").GetString(), Is.EqualTo(route));
        Assert.That(response.GetProperty("routingReason").GetString(), Is.EqualTo(reason));
    }

    [Test, Property("Rule", "BL-12")]
    public async Task CorporationOverride_AppliesOnlyToThatCorporation()
    {
        var forB = await CreateAsync(SeededCorporations.ApiKeyB, b => b["estimatedDamageAmount"] = 5_000m);
        var forA = await CreateAsync(SeededCorporations.ApiKeyA, b => b["estimatedDamageAmount"] = 5_000m);

        Assert.That(forB.GetProperty("route").GetString(), Is.EqualTo("ExpertReview"), "B overrides DE to 5000");
        Assert.That(forA.GetProperty("route").GetString(), Is.EqualTo("AutomaticReview"), "A uses the country default of 10000");
    }

    [TestCase("AU", "AUD", 12_000, "ExpertReview")]
    [TestCase("AU", "AUD", 11_999, "AutomaticReview")]
    [TestCase("US", "USD", 15_000, "ExpertReview")]
    [TestCase("US", "USD", 14_999, "AutomaticReview")]
    [Property("Rule", "BL-11")]
    public async Task CountryDefaults_AreReadFromTheDatabase(string country, string currency, int amount, string route)
    {
        var response = await CreateAsync(SeededCorporations.ApiKeyA, b =>
        {
            b["countryCode"] = country;
            b["currency"] = currency;
            b["estimatedDamageAmount"] = amount;
        });

        Assert.That(response.GetProperty("route").GetString(), Is.EqualTo(route));
    }

    [TestCase("Fire", "A", "DamageTypeRequiresExpert")]
    [TestCase("Storm", "A", "RequiredDocumentsPresent")]
    [TestCase("Storm", "B", "DamageTypeRequiresExpert")]
    [Property("Rule", "BL-13")]
    public async Task AlwaysExpertDamageTypes_AreConfiguredPerCorporation(string damageType, string corporation, string reason)
    {
        var key = corporation == "A" ? SeededCorporations.ApiKeyA : SeededCorporations.ApiKeyB;

        var response = await CreateAsync(key, b => b["damageType"] = damageType);

        Assert.That(response.GetProperty("routingReason").GetString(), Is.EqualTo(reason));
    }

    [TestCase("Invoice")]
    [TestCase("CostEstimate")]
    [Property("Rule", "BL-30")]
    public async Task PhotoAndInvoiceOrEstimate_IsAutomaticReview(string second)
    {
        var response = await CreateAsync(SeededCorporations.ApiKeyA, b => b["documents"] = IntakeRequests.Documents("DamagePhoto", second));

        Assert.That(response.GetProperty("route").GetString(), Is.EqualTo("AutomaticReview"));
        Assert.That(response.GetProperty("routingReason").GetString(), Is.EqualTo("RequiredDocumentsPresent"));
        Assert.That(response.GetProperty("status").GetString(), Is.EqualTo("Open"));
        Assert.That(Missing(response), Is.Empty);
    }

    [TestCase(new string[0], new[] { "DamagePhoto", "InvoiceOrCostEstimate" })]
    [TestCase(new[] { "Invoice" }, new[] { "DamagePhoto" })]
    [TestCase(new[] { "CostEstimate", "Other" }, new[] { "DamagePhoto" })]
    [TestCase(new[] { "DamagePhoto" }, new[] { "InvoiceOrCostEstimate" })]
    [TestCase(new[] { "Other", "Other" }, new[] { "DamagePhoto", "InvoiceOrCostEstimate" })]
    [Property("Rule", "BL-31"), Property("Rule", "BL-50")]
    public async Task ManualReview_ListsWhatIsMissing_AndAwaitsDocuments(string[] documents, string[] expectedMissing)
    {
        var response = await CreateAsync(SeededCorporations.ApiKeyA, b => b["documents"] = IntakeRequests.Documents(documents));

        Assert.That(response.GetProperty("route").GetString(), Is.EqualTo("ManualReview"));
        Assert.That(response.GetProperty("routingReason").GetString(), Is.EqualTo("RequiredDocumentsMissing"));
        Assert.That(response.GetProperty("status").GetString(), Is.EqualTo("AwaitingDocuments"));
        Assert.That(Missing(response), Is.EqualTo(expectedMissing), "DamagePhoto comes first");
    }

    [Test, Property("Rule", "BL-31")]
    public async Task ExpertReview_HasNoMissingDocuments_EvenWithoutAny()
    {
        var response = await CreateAsync(SeededCorporations.ApiKeyA, b =>
        {
            b["isEmergency"] = true;
            b["documents"] = IntakeRequests.Documents();
        });

        Assert.That(response.GetProperty("route").GetString(), Is.EqualTo("ExpertReview"));
        Assert.That(Missing(response), Is.Empty);
    }
}
