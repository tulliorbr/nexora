using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Nexora.Modules.Identity.Infrastructure;

/// <summary>
/// Checks that the access token's session is still active (AUTH-006.FR-02/FR-08). The status is cached for at most
/// <see cref="SessionOptions.RevocationCacheSeconds"/> (D-010), and evicted immediately when this instance revokes it.
/// Uses its own short connection: <c>identity</c> tables have no RLS and this runs before the unit of work.
/// </summary>
internal sealed class SessionValidator(
    NpgsqlDataSource dataSource,
    IMemoryCache cache,
    IOptions<SessionOptions> options,
    TimeProvider clock)
{
    public async Task<bool> IsActiveAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        var cacheSeconds = options.Value.RevocationCacheSeconds;
        var key = CacheKey(sessionId);
        if (cacheSeconds > 0 && cache.TryGetValue(key, out bool cached))
        {
            return cached;
        }

        await using var command = dataSource.CreateCommand(
            "SELECT revoked_at IS NULL AND idle_expires_at > $2 AND absolute_expires_at > $2 FROM identity.sessions WHERE id = $1");
        command.Parameters.Add(new NpgsqlParameter { Value = sessionId });
        command.Parameters.Add(new NpgsqlParameter { Value = clock.GetUtcNow() });
        var active = await command.ExecuteScalarAsync(cancellationToken) is true;
        if (cacheSeconds > 0)
        {
            cache.Set(key, active, TimeSpan.FromSeconds(cacheSeconds));
        }

        return active;
    }

    public void Evict(Guid sessionId) => cache.Remove(CacheKey(sessionId));

    private static string CacheKey(Guid sessionId) => $"identity:session:{sessionId:N}";
}
