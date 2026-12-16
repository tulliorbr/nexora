using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Nexora.BuildingBlocks.Ids;
using Nexora.Modules.Audit.Contracts;
using Nexora.Modules.Identity.Domain;
using Nexora.Modules.Identity.Infrastructure;

namespace Nexora.Modules.Identity.Application;

internal sealed record IssuedSession(Session Session, string AccessToken, string RefreshToken);

/// <summary>Creates sessions, refresh tokens and access tokens (AUTH-006.FR-01/FR-07) and revokes sessions in bulk.</summary>
internal sealed class SessionIssuer(
    IdentityDbContext db,
    IIdGenerator ids,
    TimeProvider clock,
    AccessTokenIssuer accessTokens,
    IAuditLog audit,
    IOptions<SessionOptions> options)
{
    public async Task<IssuedSession> StartAsync(User user, string authMethod, HttpContext http, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var settings = options.Value;

        // AUTH-006.FR-07: the 21st session evicts the least recently used one.
        var active = await db.Sessions
            .Where(s => s.UserId == user.Id && s.RevokedAt == null && s.IdleExpiresAt > now && s.AbsoluteExpiresAt > now)
            .OrderBy(s => s.LastSeenAt)
            .ToListAsync(cancellationToken);
        foreach (var stale in active.Take(Math.Max(0, active.Count - settings.MaxActiveSessions + 1)))
        {
            stale.Revoke(SessionRevokeReason.SessionLimit, now);
            audit.RecordUserEvent(AuditActions.UserSessionRevoked, user.Id, AuditActor.User(user.Id, user.DisplayName),
                stale.Id.ToString(), new Dictionary<string, object?> { ["reason"] = "session_limit" });
        }

        var session = Session.Start(
            ids.NewId(), user.Id, authMethod, http.Request.Headers.UserAgent.ToString(), http.Connection.RemoteIpAddress,
            now, TimeSpan.FromDays(settings.IdleDays), TimeSpan.FromDays(settings.AbsoluteDays));
        var (refreshToken, refreshHash) = SecureToken.Generate();
        db.Sessions.Add(session);
        db.RefreshTokens.Add(RefreshToken.Create(ids.NewId(), session.Id, refreshHash, now));
        return new IssuedSession(session, accessTokens.Issue(user.Id, session.Id), refreshToken);
    }

    /// <summary>Rotates the live refresh token of a session and issues a new access token (AUTH-004.FR-09).</summary>
    public async Task<IssuedSession> RotateAsync(Session session, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var live = await db.RefreshTokens.SingleOrDefaultAsync(r => r.SessionId == session.Id && r.UsedAt == null, cancellationToken);
        // Two steps: the partial unique index allows only one live token per session at any statement.
        live?.MarkUsed(now);
        await db.SaveChangesAsync(cancellationToken);

        var (refreshToken, refreshHash) = SecureToken.Generate();
        var successor = RefreshToken.Create(ids.NewId(), session.Id, refreshHash, now);
        db.RefreshTokens.Add(successor);
        live?.ReplaceWith(successor.Id);
        return new IssuedSession(session, accessTokens.Issue(session.UserId, session.Id), refreshToken);
    }

    /// <summary>Revokes every active session of the user except <paramref name="keep"/>; returns the revoked ids.</summary>
    public async Task<IReadOnlyList<Guid>> RevokeAllAsync(Guid userId, SessionRevokeReason reason, Guid? keep, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var sessions = await db.Sessions
            .Where(s => s.UserId == userId && s.RevokedAt == null && s.Id != keep)
            .ToListAsync(cancellationToken);
        foreach (var session in sessions)
        {
            session.Revoke(reason, now);
        }

        return [.. sessions.Select(s => s.Id)];
    }

    public void WriteCookies(HttpResponse response, IssuedSession issued) =>
        AuthCookies.Write(
            response,
            issued.AccessToken,
            accessTokens.Lifetime,
            issued.RefreshToken,
            issued.Session.AbsoluteExpiresAt - clock.GetUtcNow());
}
