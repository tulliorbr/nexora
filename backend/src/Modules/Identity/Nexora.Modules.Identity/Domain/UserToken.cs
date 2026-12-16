namespace Nexora.Modules.Identity.Domain;

internal enum UserTokenPurpose
{
    EmailVerification,
    PasswordReset,
}

/// <summary>One-time token for e-mail verification (24 h) or password reset (30 min); only the hash is stored.</summary>
internal sealed class UserToken
{
    public static readonly TimeSpan EmailVerificationLifetime = TimeSpan.FromHours(24);
    public static readonly TimeSpan PasswordResetLifetime = TimeSpan.FromMinutes(30);

    private UserToken()
    {
    }

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public UserTokenPurpose Purpose { get; private set; }

    public byte[] TokenHash { get; private set; } = [];

    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset? ConsumedAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static UserToken Create(Guid id, Guid userId, UserTokenPurpose purpose, byte[] tokenHash, DateTimeOffset now) =>
        new()
        {
            Id = id,
            UserId = userId,
            Purpose = purpose,
            TokenHash = tokenHash,
            CreatedAt = now,
            ExpiresAt = now + (purpose == UserTokenPurpose.EmailVerification ? EmailVerificationLifetime : PasswordResetLifetime),
        };

    public bool IsUsable(DateTimeOffset now) => ConsumedAt is null && now < ExpiresAt;
}
