using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Nexora.BuildingBlocks.Http;
using Nexora.BuildingBlocks.Persistence;
using Nexora.BuildingBlocks.RateLimiting;
using Nexora.Modules.Audit.Contracts;
using Nexora.Modules.Identity.Contracts;
using Nexora.Modules.Identity.Domain;
using Nexora.Modules.Identity.Infrastructure;
using Nexora.Modules.Notifications.Contracts;

namespace Nexora.Modules.Identity.Application;

internal sealed record LoginRequest(string? Email, string? Password);

internal sealed record UserSummary(Guid Id, string DisplayName, string Email);

internal sealed record LoginResponse(UserSummary User, IReadOnlyList<UserOrganization> Organizations, Guid? LastActiveOrganizationId);

internal sealed record MeResponse(Guid Id, string DisplayName, string Email, IReadOnlyList<string> LoginMethods, Guid? LastActiveOrganizationId);

internal sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(r => r.Email).NotEmpty().WithMessage("Informe o e-mail.").MaximumLength(EmailAddress.MaxLength);
        RuleFor(r => r.Password).NotEmpty().WithMessage("Informe a senha.").MaximumLength(1024);
    }
}

/// <summary>AUTH-003 + AUTH-007: uniform failures, lockout, verified e-mail required, new session on every login.</summary>
internal sealed class LoginHandler(
    IdentityDbContext db,
    IUnitOfWork unitOfWork,
    PasswordHashing hashing,
    TimeProvider clock,
    SessionIssuer sessions,
    IUserOrganizations organizations,
    IEmailOutbox emails,
    IAuditLog audit,
    IRateLimitGate rateLimits)
{
    public async Task<IResult> HandleAsync(LoginRequest request, HttpContext http, CancellationToken cancellationToken)
    {
        var normalized = EmailAddress.Normalize(request.Email!);
        if (rateLimits.TryAcquire(RateLimitPolicies.LoginAccount, $"{RateLimitingRegistration.ClientIp(http)}|{normalized}") is { } retryAfter)
        {
            http.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(System.Globalization.CultureInfo.InvariantCulture);
            return RateLimitingRegistration.TooManyRequests((int)Math.Ceiling(retryAfter.TotalSeconds)).ToProblem();
        }

        var now = clock.GetUtcNow();
        var user = await db.Users.SingleOrDefaultAsync(u => u.EmailNormalized == normalized, cancellationToken);
        if (user is null || user.Status == UserStatus.Deleted || user.PasswordHash is null)
        {
            hashing.VerifyDummy(request.Password!); // AUTH-003.FR-03/FR-05: same cost, same answer
            IdentityMetrics.LoginAttempt("invalid_credentials");
            return IdentityErrors.InvalidCredentials.ToProblem();
        }

        var actor = AuditActor.User(user.Id, user.DisplayName);
        if (user.IsLockedOut(now))
        {
            hashing.Verify(user.PasswordHash, request.Password!);
            IdentityMetrics.LoginAttempt("locked");
            return IdentityErrors.InvalidCredentials.ToProblem();
        }

        var check = hashing.Verify(user.PasswordHash, request.Password!);
        if (check == PasswordCheck.Failed)
        {
            var failure = user.RegisterFailedLogin(now);
            await unitOfWork.SetUserAsync(user.Id, cancellationToken);
            audit.RecordUserEvent(AuditActions.UserLoginFailed, user.Id, actor, user.Id.ToString(),
                new Dictionary<string, object?> { ["reason"] = "invalid_password", ["failedCount"] = failure.FailedCount });
            if (failure.LockedNow)
            {
                IdentityMetrics.Lockout();
                audit.RecordUserEvent(AuditActions.UserLockedOut, user.Id, actor, user.Id.ToString(),
                    new Dictionary<string, object?> { ["until"] = failure.LockedUntil, ["lockoutCount"] = failure.LockoutCount });
                if (failure.NotifyOwner)
                {
                    emails.Enqueue(new AccountLockedEmail(user.Email, user.DisplayName, failure.LockedUntil!.Value));
                }
            }

            await unitOfWork.CommitAsync(cancellationToken);
            IdentityMetrics.LoginAttempt("invalid_credentials");
            return IdentityErrors.InvalidCredentials.ToProblem();
        }

        if (!user.CanSignIn)
        {
            IdentityMetrics.LoginAttempt("email_not_verified");
            return IdentityErrors.EmailNotVerified.ToProblem(); // revealed only after the correct password (D-008)
        }

        if (check == PasswordCheck.SuccessRehashNeeded)
        {
            user.RehashPassword(hashing.Hash(request.Password!), now); // AUTH-003.FR-06
        }

        user.RegisterSuccessfulLogin(now);
        var issued = await sessions.StartAsync(user, "password", http, cancellationToken);
        await unitOfWork.SetUserAsync(user.Id, cancellationToken);
        audit.RecordUserEvent(AuditActions.UserLoggedIn, user.Id, actor, issued.Session.Id.ToString(),
            new Dictionary<string, object?> { ["method"] = "password", ["deviceLabel"] = issued.Session.DeviceLabel });
        await unitOfWork.CommitAsync(cancellationToken);

        sessions.WriteCookies(http.Response, issued);
        Antiforgery.IssueTokens(http); // fresh pair after authentication (AUTH-003.FR-01)
        IdentityMetrics.LoginAttempt("success");
        var orgs = await organizations.ListActiveAsync(user.Id, cancellationToken);
        return TypedResults.Ok(new LoginResponse(new UserSummary(user.Id, user.DisplayName, user.Email), orgs, user.LastActiveOrganizationId));
    }
}

/// <summary>AUTH-003.FR-09: idempotent; identifies the session by the access token or, if expired, by the refresh cookie.</summary>
internal sealed class LogoutHandler(
    IdentityDbContext db,
    IUnitOfWork unitOfWork,
    TimeProvider clock,
    ICurrentUser currentUser,
    SessionValidator sessionValidator,
    IAuditLog audit)
{
    public async Task<IResult> HandleAsync(HttpContext http, CancellationToken cancellationToken)
    {
        var session = await FindSessionAsync(http, cancellationToken);
        if (session is not null && session.RevokedAt is null)
        {
            var user = await db.Users.SingleAsync(u => u.Id == session.UserId, cancellationToken);
            session.Revoke(SessionRevokeReason.Logout, clock.GetUtcNow());
            await unitOfWork.SetUserAsync(user.Id, cancellationToken);
            audit.RecordUserEvent(AuditActions.UserLoggedOut, user.Id, AuditActor.User(user.Id, user.DisplayName), session.Id.ToString());
            await unitOfWork.CommitAsync(cancellationToken);
            sessionValidator.Evict(session.Id);
        }

        AuthCookies.Clear(http.Response);
        http.User = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity());
        Antiforgery.IssueTokens(http);
        return TypedResults.NoContent();
    }

    private async Task<Session?> FindSessionAsync(HttpContext http, CancellationToken cancellationToken)
    {
        if (currentUser.IsAuthenticated)
        {
            var sessionId = currentUser.SessionId;
            return await db.Sessions.SingleOrDefaultAsync(s => s.Id == sessionId, cancellationToken);
        }

        var hash = SecureToken.HashOf(http.Request.Cookies[AuthCookies.RefreshToken]);
        if (hash is null)
        {
            return null;
        }

        var sessionIdFromRefresh = await db.RefreshTokens
            .Where(r => r.TokenHash == hash)
            .Select(r => (Guid?)r.SessionId)
            .SingleOrDefaultAsync(cancellationToken);
        return sessionIdFromRefresh is null
            ? null
            : await db.Sessions.SingleOrDefaultAsync(s => s.Id == sessionIdFromRefresh, cancellationToken);
    }
}

/// <summary>AUTH-003.FR-10.</summary>
internal sealed class MeHandler(IdentityDbContext db, ICurrentUser currentUser)
{
    public async Task<IResult> HandleAsync(CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == userId && u.Status != UserStatus.Deleted, cancellationToken);
        if (user is null)
        {
            return IdentityErrors.Unauthenticated.ToProblem();
        }

        List<string> methods = user.PasswordHash is null ? [] : ["password"];
        return TypedResults.Ok(new MeResponse(user.Id, user.DisplayName, user.Email, methods, user.LastActiveOrganizationId));
    }
}
