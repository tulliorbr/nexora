using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Nexora.BuildingBlocks.Persistence;
using Nexora.Modules.Identity.Domain;

namespace Nexora.Modules.Identity.Infrastructure;

/// <summary>
/// Hourly maintenance on the <c>nexora_system</c> connection (specs/04-architecture §10): purges accounts still
/// pending after 7 days (AUTH-001.FR-08, NFR-PRIV-02) and one-time tokens expired for more than a day. Session and
/// refresh token cleanup (AUTH-006.FR-12) is added with M2.
/// </summary>
internal sealed partial class IdentityCleanupJob(
    SystemDbContextFactory contexts,
    TimeProvider clock,
    Microsoft.Extensions.Options.IOptions<IdentityCleanupOptions> options,
    ILogger<IdentityCleanupJob> logger) : BackgroundService
{
    public static readonly TimeSpan PendingAccountLifetime = TimeSpan.FromDays(7);
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);
    private const long AdvisoryLockId = 0x4E58_0001; // "NX" + job 1

    public async Task<int> RunOnceAsync(CancellationToken cancellationToken)
    {
        await using var db = contexts.Create<IdentityDbContext>(o => new IdentityDbContext(o));
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var locked = await db.Database
            .SqlQuery<bool>($"SELECT pg_try_advisory_xact_lock({AdvisoryLockId}) AS \"Value\"")
            .SingleAsync(cancellationToken);
        if (!locked)
        {
            return 0; // another instance is running it
        }

        var now = clock.GetUtcNow();
        var cutoff = now - PendingAccountLifetime;
        var purged = await db.Users
            .Where(u => u.Status == UserStatus.PendingVerification && u.CreatedAt < cutoff)
            .ExecuteDeleteAsync(cancellationToken); // tokens go with ON DELETE CASCADE
        var tokens = await db.UserTokens
            .Where(t => t.ExpiresAt < now.AddDays(-1))
            .ExecuteDeleteAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        LogRun(purged, tokens);
        return purged;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled)
        {
            return; // tests drive RunOnceAsync explicitly (NFR-ENV-04)
        }

        using var timer = new PeriodicTimer(Interval, clock);
        do
        {
            try
            {
                await RunOnceAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogFailure(ex);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Identity cleanup: {PurgedAccounts} pending accounts and {Tokens} expired tokens removed")]
    private partial void LogRun(int purgedAccounts, int tokens);

    [LoggerMessage(Level = LogLevel.Error, Message = "Identity cleanup failed")]
    private partial void LogFailure(Exception exception);
}
