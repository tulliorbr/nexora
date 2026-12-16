using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using Nexora.BuildingBlocks.Persistence;
using Nexora.Migrations;

namespace Nexora.Api.Health;

/// <summary>Ready only when every migration known to this build is applied (OBS-002). Never applies migrations.</summary>
internal sealed class MigrationsHealthCheck(IOptions<DatabaseOptions> options) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        await using var db = MigrationsDbContext.Create(options.Value.App);
        var pending = (await db.Database.GetPendingMigrationsAsync(cancellationToken)).ToList();
        return pending.Count == 0
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy($"{pending.Count} pending migration(s).");
    }
}
