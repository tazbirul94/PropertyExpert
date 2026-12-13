using DamageAssessment.Application.AssessmentRequests;
using DamageAssessment.Domain.AssessmentRequests;
using DamageAssessment.Domain.Corporations;
using DamageAssessment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DamageAssessment.IntegrationTests.Persistence;

/// <summary>The repository decides duplicates with the database's unique index, not with a prior lookup (BL-45).</summary>
[TestFixture]
public sealed class AssessmentRequestRepositoryTests : IDisposable
{
    private readonly TestApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    // Each scope is one unit of work, like one HTTP request: its own DbContext and its own tracked entities.
    private IAssessmentRequestRepository Repository(out IServiceScope scope)
    {
        scope = _factory.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<IAssessmentRequestRepository>();
    }

    private static readonly DateTimeOffset Now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    [SetUp]
    public Task SetUp() => PostgresFixture.ResetRequestsAsync();

    private static AssessmentRequest NewRequest(Guid corporationId, string externalOrderId = "ORD-1") =>
        AssessmentRequest.Create(
            Guid.CreateVersion7(),
            corporationId,
            new IntakeData(externalOrderId, "DE", "EUR", 100m, DamageType.Water, new DateOnly(2026, 11, 18), false, [DocumentType.DamagePhoto]),
            RoutingConfiguration.For(10_000m, null, []),
            Now);

    [Test, Property("Rule", "BL-45")]
    public async Task TryAdd_ReturnsFalseForADuplicateOrderId_AndStoresNothingOfTheLoser()
    {
        var winner = NewRequest(SeededCorporations.A);
        var loser = NewRequest(SeededCorporations.A);

        var firstAdded = await Repository(out var firstScope).TryAddAsync(winner, CancellationToken.None);
        firstScope.Dispose();
        var secondRepository = Repository(out var secondScope);
        using var _ = secondScope;
        var secondAdded = await secondRepository.TryAddAsync(loser, CancellationToken.None);
        var found = await secondRepository.FindByExternalOrderIdAsync(SeededCorporations.A, "ORD-1", CancellationToken.None);

        Assert.That(firstAdded, Is.True);
        Assert.That(secondAdded, Is.False);
        Assert.That(found?.Id, Is.EqualTo(winner.Id), "the same scope can read the winner right after losing");
        await using var check = PostgresFixture.CreateDbContext();
        Assert.That(await check.AssessmentRequests.CountAsync(), Is.EqualTo(1));
        Assert.That(await check.AssessmentRequests.SelectMany(r => r.History).CountAsync(), Is.EqualTo(1), "no history row of the loser");
    }

    [Test, Property("Rule", "BL-04")]
    public async Task TryAdd_AcceptsTheSameOrderIdForAnotherCorporation()
    {
        var repository = Repository(out var scope);
        using var _ = scope;

        Assert.That(await repository.TryAddAsync(NewRequest(SeededCorporations.A), CancellationToken.None), Is.True);
        Assert.That(await repository.TryAddAsync(NewRequest(SeededCorporations.B), CancellationToken.None), Is.True);
    }

    [Test, Property("Rule", "BL-03")]
    public async Task Find_IsScopedByCorporation()
    {
        var request = NewRequest(SeededCorporations.A);
        await Repository(out var writeScope).TryAddAsync(request, CancellationToken.None);
        writeScope.Dispose();
        var readRepository = Repository(out var readScope);
        using var _ = readScope;

        Assert.That(await readRepository.FindAsync(SeededCorporations.A, request.Id, CancellationToken.None), Is.Not.Null);
        Assert.That(await readRepository.FindAsync(SeededCorporations.B, request.Id, CancellationToken.None), Is.Null);
        Assert.That(await readRepository.FindByExternalOrderIdAsync(SeededCorporations.B, "ORD-1", CancellationToken.None), Is.Null);
    }
}
