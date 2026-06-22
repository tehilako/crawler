using Crawl.Infrastructure.Persistence;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Crawl.Infrastructure.Health;

public sealed class DatabaseHealthCheck : IHealthCheck
{
    private readonly CrawlDbContext _db;

    public DatabaseHealthCheck(CrawlDbContext db)
    {
        _db = db;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        return await _db.Database.CanConnectAsync(cancellationToken)
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy("Cannot connect to database.");
    }
}
