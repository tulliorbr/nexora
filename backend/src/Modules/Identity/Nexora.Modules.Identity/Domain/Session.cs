namespace Nexora.Modules.Identity.Domain;

internal enum SessionRevokeReason
{
    Logout,
    UserRevoked,
    PasswordReset,
    PasswordChanged,
    RefreshReuse,
    SessionLimit,
    AccountDeleted,
}

/// <summary>Login session = refresh token family (AUTH-006). <see cref="Id"/> is the access token's <c>sid</c>.</summary>
internal sealed class Session
{
    public const int MaxUserAgentLength = 512;

    private Session()
    {
    }

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public string AuthMethod { get; private set; } = string.Empty;

    public string DeviceLabel { get; private set; } = string.Empty;

    public string? UserAgent { get; private set; }

    public System.Net.IPAddress? CreatedIp { get; private set; }

    public System.Net.IPAddress? LastIp { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset LastSeenAt { get; private set; }

    public DateTimeOffset IdleExpiresAt { get; private set; }

    public DateTimeOffset AbsoluteExpiresAt { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public SessionRevokeReason? RevokeReason { get; private set; }

    public static Session Start(
        Guid id, Guid userId, string authMethod, string? userAgent, System.Net.IPAddress? ip,
        DateTimeOffset now, TimeSpan idleLifetime, TimeSpan absoluteLifetime)
    {
        var absolute = now + absoluteLifetime;
        var idle = now + idleLifetime;
        return new Session
        {
            Id = id,
            UserId = userId,
            AuthMethod = authMethod,
            DeviceLabel = Domain.DeviceLabel.FromUserAgent(userAgent),
            UserAgent = userAgent is { Length: > MaxUserAgentLength } ? userAgent[..MaxUserAgentLength] : userAgent,
            CreatedIp = ip,
            LastIp = ip,
            CreatedAt = now,
            LastSeenAt = now,
            IdleExpiresAt = idle < absolute ? idle : absolute,
            AbsoluteExpiresAt = absolute,
        };
    }

    public bool IsActive(DateTimeOffset now) => RevokedAt is null && now < IdleExpiresAt && now < AbsoluteExpiresAt;

    public void Revoke(SessionRevokeReason reason, DateTimeOffset now)
    {
        if (RevokedAt is not null)
        {
            return;
        }

        RevokedAt = now;
        RevokeReason = reason;
    }
}
