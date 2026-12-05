using Microsoft.Extensions.Diagnostics.HealthChecks;
using Tms.Infrastructure.Persistence;

namespace Tms.Api.Configuration;

/// <summary>Reports Unhealthy when the SQLite database cannot be reached.</summary>
public sealed class DatabaseHealthCheck(TmsDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await db.Database.CanConnectAsync(cancellationToken)
                ? HealthCheckResult.Healthy("Database is reachable.")
                : HealthCheckResult.Unhealthy("Database is not reachable.");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Database check failed.", ex);
        }
    }
}
