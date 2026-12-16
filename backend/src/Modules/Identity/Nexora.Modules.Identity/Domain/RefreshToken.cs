namespace Nexora.Modules.Identity.Domain;

/// <summary>Opaque refresh token of a session; rotated on every use (AUTH-006). Only the hash is stored.</summary>
internal sealed class RefreshToken
{
    private RefreshToken()
    {
    }

    public Guid Id { get; private set; }

    public Guid SessionId { get; private set; }

    public byte[] TokenHash { get; private set; } = [];

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? UsedAt { get; private set; }

    public Guid? ReplacedById { get; private set; }

    public static RefreshToken Create(Guid id, Guid sessionId, byte[] tokenHash, DateTimeOffset now) =>
        new() { Id = id, SessionId = sessionId, TokenHash = tokenHash, CreatedAt = now };

    public void MarkUsed(DateTimeOffset now) => UsedAt = now;

    public void ReplaceWith(Guid successorId) => ReplacedById = successorId;
}
