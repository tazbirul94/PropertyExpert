using DamageAssessment.Application.Common;

namespace DamageAssessment.Infrastructure.Persistence;

internal sealed class DatabaseProbe(AppDbContext db) : IDatabaseProbe
{
    public Task<bool> CanConnectAsync(CancellationToken cancellationToken) => db.Database.CanConnectAsync(cancellationToken);
}
