namespace DamageAssessment.Application.Common;

/// <summary>Port for the health endpoint: can the service reach its database?</summary>
public interface IDatabaseProbe
{
    Task<bool> CanConnectAsync(CancellationToken cancellationToken);
}
