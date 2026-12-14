using Microsoft.Extensions.Diagnostics.HealthChecks;
using Travelio.Infrastructure.Persistence;

namespace Travelio.API.Services;

public sealed class DatabaseHealthCheck : IHealthCheck
{
    private readonly TravelioDbContext _db;

    public DatabaseHealthCheck(TravelioDbContext db)
    {
        _db = db;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        var canConnect = await _db.Database.CanConnectAsync(cancellationToken);
        return canConnect
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy("The database is unavailable.");
    }
}
