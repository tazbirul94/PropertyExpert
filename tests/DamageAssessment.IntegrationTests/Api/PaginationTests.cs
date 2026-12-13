using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace DamageAssessment.IntegrationTests;

/// <summary>
/// Keyset pagination (Plan decision 10, BL-81, T-09): no request skipped or repeated while others are created, including requests
/// created at the same instant.
/// </summary>
[TestFixture]
public sealed class PaginationTests : ApiTestFixtureBase
{
    private async Task<Guid> CreateAsync(string orderId, string apiKey = SeededCorporations.ApiKeyA)
    {
        var body = IntakeRequests.Valid();
        body["externalOrderId"] = orderId;
        var response = await IntakeRequests.PostAsync(Client, apiKey, body);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    /// <summary>Follows nextCursor until it is null. <paramref name="afterEachPage"/> runs between two calls, to change the data mid-walk.</summary>
    private async Task<List<(string OrderId, Guid Id)>> WalkAsync(
        int pageSize, string? apiKey = SeededCorporations.ApiKeyA, string extra = "", Func<int, Task>? afterEachPage = null)
    {
        var seen = new List<(string, Guid)>();
        string? cursor = null;
        for (var page = 1; ; page++)
        {
            var query = $"pageSize={pageSize}{extra}" + (cursor is null ? "" : $"&cursor={cursor}");
            var response = await IntakeRequests.ListAsync(Client, apiKey, query);
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), await response.Content.ReadAsStringAsync());
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            var items = body.GetProperty("items").EnumerateArray().ToList();
            Assert.That(items, Has.Count.LessThanOrEqualTo(pageSize));
            seen.AddRange(items.Select(i => (i.GetProperty("externalOrderId").GetString()!, i.GetProperty("id").GetGuid())));

            var next = body.GetProperty("nextCursor");
            if (next.ValueKind == JsonValueKind.Null)
            {
                return seen;
            }

            Assert.That(items, Has.Count.EqualTo(pageSize), "a page that has a successor is full");
            cursor = next.GetString();
            Assert.That(page, Is.LessThan(500), "the walk must end");
            if (afterEachPage is not null)
            {
                await afterEachPage(page);
            }
        }
    }

    [TestCase(1, 7)]
    [TestCase(3, 7)]
    [TestCase(7, 7)]   // exactly one full page: the last page must not announce another
    [TestCase(10, 7)]
    [Test, Property("Rule", "BL-81"), Property("Rule", "BL-82")]
    public async Task Walk_ReturnsEveryRequestOnce_NewestFirst(int pageSize, int count)
    {
        var expected = new List<string>();
        for (var i = 1; i <= count; i++)
        {
            await CreateAsync($"ORD-{i:D2}");
            expected.Insert(0, $"ORD-{i:D2}");
            Factory.Clock.Advance(TimeSpan.FromSeconds(1));
        }

        var seen = await WalkAsync(pageSize);

        Assert.That(seen.Select(s => s.OrderId), Is.EqualTo(expected));
    }

    [Test, Property("Rule", "BL-81"), Property("Rule", "BL-82")]
    public async Task ExactlyFullLastPage_HasNullNextCursor()
    {
        await CreateAsync("ORD-1");
        await CreateAsync("ORD-2");

        var body = await (await IntakeRequests.ListAsync(Client, SeededCorporations.ApiKeyA, "pageSize=2")).Content.ReadFromJsonAsync<JsonElement>();

        Assert.That(body.GetProperty("items").GetArrayLength(), Is.EqualTo(2));
        Assert.That(body.GetProperty("nextCursor").ValueKind, Is.EqualTo(JsonValueKind.Null));
    }

    [Test, Property("Rule", "BL-81")]
    public async Task RequestsCreatedAtTheSameInstant_AreNeitherSkippedNorRepeated_AcrossPageBoundaries()
    {
        // The fake clock never moves: all 25 requests carry the identical creation time, so only the id tiebreaker orders them.
        var ids = new List<Guid>();
        for (var i = 1; i <= 25; i++)
        {
            ids.Add(await CreateAsync($"ORD-{i:D2}"));
        }

        var seenSmall = await WalkAsync(pageSize: 4);
        var seenOther = await WalkAsync(pageSize: 25);

        Assert.That(seenSmall.Select(s => s.Id), Is.EquivalentTo(ids), "every request exactly once");
        Assert.That(seenSmall.Select(s => s.Id).Distinct().Count(), Is.EqualTo(25));
        Assert.That(seenSmall.Select(s => s.Id), Is.EqualTo(seenOther.Select(s => s.Id)), "the order does not depend on the page size");
        Assert.That(seenSmall.Select(s => s.Id), Is.Ordered.Descending, "ties are broken by id, newest id first");
    }

    [Test, Property("Rule", "BL-81"), Property("Rule", "BL-71")]
    public async Task RequestsInsertedConcurrently_AtTheSameInstant_AreAllListedOnce()
    {
        var barrier = new TaskCompletionSource();
        var inserts = Enumerable.Range(1, 30).Select(async i =>
        {
            await barrier.Task;
            return await CreateAsync($"ORD-{i:D2}");
        }).ToArray();
        barrier.SetResult();
        var ids = await Task.WhenAll(inserts);

        var seen = await WalkAsync(pageSize: 7);

        Assert.That(seen.Select(s => s.Id), Is.EquivalentTo(ids));
        Assert.That(seen.Select(s => s.Id).Distinct().Count(), Is.EqualTo(30));
    }

    [Test, Property("Rule", "BL-81")]
    public async Task NewRequestsCreatedBetweenPages_DoNotShiftLaterPages()
    {
        var original = new List<Guid>();
        for (var i = 1; i <= 12; i++)
        {
            original.Add(await CreateAsync($"ORD-{i:D2}"));
            Factory.Clock.Advance(TimeSpan.FromSeconds(1));
        }

        // After every page, three newer requests arrive. With OFFSET paging each page would repeat three items of the previous one.
        var created = 0;
        var seen = await WalkAsync(
            pageSize: 5,
            afterEachPage: async _ =>
            {
                for (var k = 0; k < 3; k++)
                {
                    await CreateAsync($"NEW-{++created:D2}");
                    Factory.Clock.Advance(TimeSpan.FromSeconds(1));
                }
            });

        var ids = seen.Select(s => s.Id).ToList();
        Assert.That(ids.Distinct().Count(), Is.EqualTo(ids.Count), "no request twice");
        Assert.That(ids, Is.SupersetOf(original), "no request skipped");
        Assert.That(seen.Select(s => s.OrderId), Is.EqualTo(Enumerable.Range(1, 12).Reverse().Select(i => $"ORD-{i:D2}")), "only the original 12, in order");
    }

    [Test, Property("Rule", "BL-81")]
    public async Task InsertsRunningInParallelWithTheWalk_NeverCauseASkipOrARepeat()
    {
        var original = new List<Guid>();
        for (var i = 1; i <= 40; i++)
        {
            original.Add(await CreateAsync($"ORD-{i:D2}"));
            Factory.Clock.Advance(TimeSpan.FromSeconds(1));
        }

        using var stop = new CancellationTokenSource();
        var writers = Enumerable.Range(0, 3).Select(w => Task.Run(async () =>
        {
            for (var n = 0; !stop.IsCancellationRequested; n++)
            {
                await CreateAsync($"LIVE-{w}-{n:D4}");
                Factory.Clock.Advance(TimeSpan.FromMilliseconds(10));
            }
        })).ToArray();

        List<(string OrderId, Guid Id)> seen;
        try
        {
            seen = await WalkAsync(pageSize: 6);
        }
        finally
        {
            stop.Cancel();
            await Task.WhenAll(writers);
        }

        var ids = seen.Select(s => s.Id).ToList();
        Assert.That(ids.Distinct().Count(), Is.EqualTo(ids.Count), "no request twice");
        Assert.That(ids, Is.SupersetOf(original), "no request skipped");
        Assert.That(
            seen.Select(s => s.OrderId).Where(o => o.StartsWith("ORD-", StringComparison.Ordinal)),
            Is.EqualTo(Enumerable.Range(1, 40).Reverse().Select(i => $"ORD-{i:D2}")),
            "the original requests keep their order");
    }

    [Test, Property("Rule", "BL-81"), Property("Rule", "BL-83")]
    public async Task Walk_WithAFilter_ReturnsExactlyTheMatches_OfOneTenant()
    {
        var wanted = new List<Guid>();
        for (var i = 1; i <= 9; i++)
        {
            var body = IntakeRequests.Valid();
            body["externalOrderId"] = $"ORD-{i:D2}";
            body["countryCode"] = i % 3 == 0 ? "AU" : "DE";
            body["currency"] = i % 3 == 0 ? "AUD" : "EUR";
            var created = await IntakeRequests.PostAsync(Client, SeededCorporations.ApiKeyA, body);
            if (i % 3 == 0)
            {
                wanted.Add((await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid());
            }

            await CreateAsync($"B-{i:D2}", SeededCorporations.ApiKeyB);
        }

        var seen = await WalkAsync(pageSize: 2, extra: "&countryCode=AU");

        Assert.That(seen.Select(s => s.Id), Is.EquivalentTo(wanted));
    }

    [Test, Property("Rule", "BL-82")]
    public async Task ACursor_CanBeReused_AndGivesTheSamePage()
    {
        for (var i = 1; i <= 6; i++)
        {
            await CreateAsync($"ORD-{i}");
            Factory.Clock.Advance(TimeSpan.FromSeconds(1));
        }

        var first = await (await IntakeRequests.ListAsync(Client, SeededCorporations.ApiKeyA, "pageSize=2")).Content.ReadFromJsonAsync<JsonElement>();
        var cursor = first.GetProperty("nextCursor").GetString();
        var a = await (await IntakeRequests.ListAsync(Client, SeededCorporations.ApiKeyA, $"pageSize=2&cursor={cursor}")).Content.ReadAsStringAsync();
        var b = await (await IntakeRequests.ListAsync(Client, SeededCorporations.ApiKeyA, $"pageSize=2&cursor={cursor}")).Content.ReadAsStringAsync();

        Assert.That(a, Is.EqualTo(b));
    }

    [TestCase("not-base64!")]
    [TestCase("e30")]
    [Test, Property("Rule", "BL-82")]
    public async Task BadCursor_Is400_InvalidFilter(string cursor)
    {
        var response = await IntakeRequests.ListAsync(Client, SeededCorporations.ApiKeyA, $"cursor={cursor}");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(problem.GetProperty("code").GetString(), Is.EqualTo("invalid_filter"));
        Assert.That(problem.GetProperty("errors")[0].GetProperty("field").GetString(), Is.EqualTo("cursor"));
    }
}
