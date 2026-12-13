using DamageAssessment.Domain.AssessmentRequests;
using DamageAssessment.Domain.Corporations;
using DamageAssessment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace DamageAssessment.IntegrationTests.Persistence;

/// <summary>Real PostgreSQL: the guarantees the application will rely on (Plan decisions 1, 2, 7, 8).</summary>
[TestFixture]
public class AssessmentRequestPersistenceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly RoutingConfiguration Configuration = RoutingConfiguration.For(10_000m, null, [DamageType.Fire]);

    [SetUp]
    public Task SetUp() => PostgresFixture.ResetRequestsAsync();

    private static AssessmentRequest NewRequest(Guid corporationId, string externalOrderId = "ORD-1", params DocumentType[] documents) =>
        AssessmentRequest.Create(
            Guid.CreateVersion7(),
            corporationId,
            new IntakeData(externalOrderId, "DE", "EUR", 4_200.50m, DamageType.Water, new DateOnly(2026, 11, 18), false, documents),
            Configuration,
            Now);

    private static async Task SaveAsync(AssessmentRequest request)
    {
        await using var db = PostgresFixture.CreateDbContext();
        db.AssessmentRequests.Add(request);
        await db.SaveChangesAsync();
    }

    private static async Task<AssessmentRequest> LoadAsync(Guid id)
    {
        await using var db = PostgresFixture.CreateDbContext();
        return await db.AssessmentRequests.Include(r => r.History).SingleAsync(r => r.Id == id);
    }

    [Test, Property("Rule", "BL-42"), Property("Rule", "BL-86")]
    public async Task Request_RoundTripsAllFields_IncludingTheOriginalIntakeData()
    {
        var request = NewRequest(SeededCorporations.A, "ORD-1", DocumentType.Other, DocumentType.Other);
        await SaveAsync(request);

        var loaded = await LoadAsync(request.Id);

        Assert.That(loaded.CorporationId, Is.EqualTo(SeededCorporations.A));
        Assert.That(loaded.ExternalOrderId, Is.EqualTo("ORD-1"));
        Assert.That((loaded.CountryCode, loaded.Currency), Is.EqualTo(("DE", "EUR")));
        Assert.That(loaded.EstimatedDamageAmount, Is.EqualTo(4_200.50m));
        Assert.That(loaded.DamageType, Is.EqualTo(DamageType.Water));
        Assert.That(loaded.IncidentDate, Is.EqualTo(new DateOnly(2026, 11, 18)));
        Assert.That(loaded.IsEmergency, Is.False);
        Assert.That(loaded.Status, Is.EqualTo(AssessmentStatus.AwaitingDocuments));
        Assert.That(loaded.Route, Is.EqualTo(ReviewRoute.ManualReview));
        Assert.That(loaded.RoutingReason, Is.EqualTo(RoutingReason.RequiredDocumentsMissing));
        Assert.That(loaded.Version, Is.EqualTo(1));
        Assert.That(loaded.CreatedAtUtc, Is.EqualTo(Now));
        Assert.That(loaded.UpdatedAtUtc, Is.EqualTo(Now));
        Assert.That(loaded.SubmittedDocuments, Is.EqualTo(new[] { DocumentType.Other, DocumentType.Other }), "duplicates are kept");
        Assert.That(loaded.Documents, Is.EqualTo(new[] { DocumentType.Other, DocumentType.Other }));
        Assert.That(loaded.MissingDocuments, Is.EqualTo(new[] { MissingDocument.DamagePhoto, MissingDocument.InvoiceOrCostEstimate }));
    }

    [Test, Property("Rule", "BL-42"), Property("Rule", "BL-60")]
    public async Task AddingDocuments_ChangesTheCurrentList_ButNeverTheSubmittedOne()
    {
        var request = NewRequest(SeededCorporations.A, "ORD-1", DocumentType.Other);
        await SaveAsync(request);

        await using (var db = PostgresFixture.CreateDbContext())
        {
            var tracked = await db.AssessmentRequests.Include(r => r.History).SingleAsync(r => r.Id == request.Id);
            tracked.AddDocuments([DocumentType.DamagePhoto, DocumentType.Invoice], Now.AddMinutes(5));
            await db.SaveChangesAsync();
        }

        var loaded = await LoadAsync(request.Id);
        Assert.That(loaded.SubmittedDocuments, Is.EqualTo(new[] { DocumentType.Other }));
        Assert.That(loaded.Documents, Is.EqualTo(new[] { DocumentType.Other, DocumentType.DamagePhoto, DocumentType.Invoice }));
        Assert.That(loaded.Status, Is.EqualTo(AssessmentStatus.Open));
        Assert.That(loaded.Route, Is.EqualTo(ReviewRoute.AutomaticReview));
        Assert.That(loaded.RoutingReason, Is.EqualTo(RoutingReason.LateDocumentsCompleted));
        Assert.That(loaded.Version, Is.EqualTo(2));
    }

    [Test, Property("Rule", "BL-75"), Property("Rule", "BL-79")]
    public async Task History_IsPersistedAndReadBackOrderedByVersion()
    {
        var request = NewRequest(SeededCorporations.A, "ORD-1", DocumentType.DamagePhoto, DocumentType.Invoice);
        await SaveAsync(request);

        await using (var db = PostgresFixture.CreateDbContext())
        {
            var tracked = await db.AssessmentRequests.Include(r => r.History).SingleAsync(r => r.Id == request.Id);
            var sameInstant = Now.AddMinutes(1);
            tracked.Apply(TransitionAction.Start, sameInstant);
            tracked.Apply(TransitionAction.Complete, sameInstant);
            await db.SaveChangesAsync();
        }

        await using var read = PostgresFixture.CreateDbContext();
        var history = await read.AssessmentRequests
            .AsNoTracking()
            .Where(r => r.Id == request.Id)
            .SelectMany(r => r.History)
            .OrderBy(h => h.Version)
            .ToListAsync();
        Assert.That(history.Select(h => h.Version), Is.EqualTo(new[] { 1, 2, 3 }));
        Assert.That(history.Select(h => h.Trigger), Is.EqualTo(new[] { AuditTrigger.Created, AuditTrigger.Started, AuditTrigger.Completed }));
        Assert.That(history[0].StatusBefore, Is.Null);
        Assert.That(history[2].StatusBefore, Is.EqualTo(AssessmentStatus.InReview));
        Assert.That(history[2].StatusAfter, Is.EqualTo(AssessmentStatus.Completed));
    }

    [Test, Property("Rule", "BL-17")]
    public async Task ConfigurationChange_DoesNotAlterTheRouteOfAnExistingRequest()
    {
        var request = NewRequest(SeededCorporations.A, "ORD-1", DocumentType.DamagePhoto, DocumentType.Invoice);
        await SaveAsync(request);
        Assert.That(request.Route, Is.EqualTo(ReviewRoute.AutomaticReview));

        await using (var db = PostgresFixture.CreateDbContext())
        {
            // A threshold of 1 would now send this 4 200.50 request to an expert.
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE corporation_countries SET expert_threshold_override = 1 WHERE corporation_id = {0} AND country_code = 'DE'", SeededCorporations.A);
        }

        try
        {
            var loaded = await LoadAsync(request.Id);
            Assert.That(loaded.Route, Is.EqualTo(ReviewRoute.AutomaticReview));
            Assert.That(loaded.RoutingReason, Is.EqualTo(RoutingReason.RequiredDocumentsPresent));
            Assert.That(loaded.Status, Is.EqualTo(AssessmentStatus.Open));
        }
        finally
        {
            await using var restore = PostgresFixture.CreateDbContext();
            await restore.Database.ExecuteSqlRawAsync(
                "UPDATE corporation_countries SET expert_threshold_override = NULL WHERE corporation_id = {0} AND country_code = 'DE'", SeededCorporations.A);
        }
    }

    [Test, Property("Rule", "BL-04"), Property("Rule", "BL-40"), Property("Rule", "BL-45")]
    public async Task SameExternalOrderId_ForTheSameCorporation_IsRejectedByTheDatabase()
    {
        await SaveAsync(NewRequest(SeededCorporations.A, "ORD-1"));

        var duplicate = Assert.ThrowsAsync<DbUpdateException>(() => SaveAsync(NewRequest(SeededCorporations.A, "ORD-1")));

        Assert.That(duplicate!.InnerException, Is.TypeOf<PostgresException>());
        var postgres = (PostgresException)duplicate.InnerException!;
        Assert.That(postgres.SqlState, Is.EqualTo(PostgresErrorCodes.UniqueViolation));
        Assert.That(postgres.ConstraintName, Is.EqualTo("ux_assessment_requests_corporation_external_order_id"));
    }

    [Test, Property("Rule", "BL-04"), Property("Rule", "BL-41")]
    public async Task SameExternalOrderId_IsAllowedForAnotherCorporation_AndComparedCaseSensitively()
    {
        await SaveAsync(NewRequest(SeededCorporations.A, "ORD-1"));

        await SaveAsync(NewRequest(SeededCorporations.B, "ORD-1"));
        await SaveAsync(NewRequest(SeededCorporations.A, "ord-1"));

        await using var db = PostgresFixture.CreateDbContext();
        Assert.That(await db.AssessmentRequests.CountAsync(), Is.EqualTo(3));
    }

    [Test, Property("Rule", "BL-03")]
    public void Request_ForAnUnknownCorporation_IsRejectedByTheDatabase()
    {
        var orphan = Assert.ThrowsAsync<DbUpdateException>(() => SaveAsync(NewRequest(Guid.NewGuid())));

        Assert.That(((PostgresException)orphan!.InnerException!).SqlState, Is.EqualTo(PostgresErrorCodes.ForeignKeyViolation));
    }

    [Test, Property("Rule", "BL-71"), Property("Rule", "BL-72")]
    public async Task TwoChangesOnTheSameVersion_CannotBothSucceed()
    {
        var request = NewRequest(SeededCorporations.A, "ORD-1", DocumentType.DamagePhoto, DocumentType.Invoice);
        await SaveAsync(request);
        await using var first = PostgresFixture.CreateDbContext();
        await using var second = PostgresFixture.CreateDbContext();
        var a = await first.AssessmentRequests.Include(r => r.History).SingleAsync(r => r.Id == request.Id);
        var b = await second.AssessmentRequests.Include(r => r.History).SingleAsync(r => r.Id == request.Id);

        a.Apply(TransitionAction.Start, Now.AddMinutes(1));
        b.Apply(TransitionAction.Cancel, Now.AddMinutes(1));
        await first.SaveChangesAsync();

        // The loser fails either on the UPDATE's version check (DbUpdateConcurrencyException) or on the history
        // primary key (duplicate version), depending on which statement EF sends first. Both mean "stale version"
        // and both roll the whole transaction back; the application maps both to 412 (Phase 5).
        var conflict = Assert.ThrowsAsync<DbUpdateException>(() => second.SaveChangesAsync());
        Assert.That(conflict is DbUpdateConcurrencyException
            || (conflict!.InnerException as PostgresException)?.SqlState == PostgresErrorCodes.UniqueViolation,
            Is.True, $"unexpected failure: {conflict}");
        var stored = await LoadAsync(request.Id);
        Assert.That(stored.Status, Is.EqualTo(AssessmentStatus.InReview), "the first change won");
        Assert.That(stored.Version, Is.EqualTo(2));
        Assert.That(stored.History.Select(h => h.Version), Is.EquivalentTo(new[] { 1, 2 }), "the loser left no history entry");
    }

    [Test, Property("Rule", "BL-79")]
    public async Task HistoryEntry_CannotBeWrittenTwiceForTheSameVersion()
    {
        var request = NewRequest(SeededCorporations.A);
        await SaveAsync(request);

        await using var db = PostgresFixture.CreateDbContext();
        var duplicate = Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync(
            "INSERT INTO assessment_request_history (request_id, version, occurred_at_utc, trigger, status_after, route_after) " +
            "VALUES ({0}, 1, now(), 'Created', 'Open', 'ExpertReview')", request.Id));

        Assert.That(duplicate!.SqlState, Is.EqualTo(PostgresErrorCodes.UniqueViolation));
    }

    [TestCase("UPDATE assessment_request_history SET trigger = 'Cancelled'")]
    [TestCase("DELETE FROM assessment_request_history")]
    [Property("Rule", "BL-76"), Property("Rule", "BL-79a")]
    public async Task History_CannotBeUpdatedOrDeleted(string statement)
    {
        await SaveAsync(NewRequest(SeededCorporations.A));
        await using var db = PostgresFixture.CreateDbContext();

        var rejected = Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync(statement));

        Assert.That(rejected!.MessageText, Does.Contain("append-only"));
        Assert.That(await db.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM assessment_request_history").SingleAsync(), Is.EqualTo(1));
    }
}
