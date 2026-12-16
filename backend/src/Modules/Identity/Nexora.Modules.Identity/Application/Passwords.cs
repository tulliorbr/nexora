using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Nexora.BuildingBlocks.Http;
using Nexora.BuildingBlocks.Ids;
using Nexora.BuildingBlocks.Persistence;
using Nexora.BuildingBlocks.RateLimiting;
using Nexora.Modules.Audit.Contracts;
using Nexora.Modules.Identity.Contracts;
using Nexora.Modules.Identity.Domain;
using Nexora.Modules.Identity.Infrastructure;
using Nexora.Modules.Notifications.Contracts;

namespace Nexora.Modules.Identity.Application;

internal sealed record ForgotPasswordRequest(string? Email);

internal sealed record ResetPasswordRequest(string? Token, string? NewPassword);

internal sealed record ChangePasswordRequest(string? CurrentPassword, string? NewPassword);

internal sealed class ForgotPasswordRequestValidator : AbstractValidator<ForgotPasswordRequest>
{
    public ForgotPasswordRequestValidator() =>
        RuleFor(r => r.Email).Must(EmailAddress.IsValid).WithMessage("Informe um e-mail válido.");
}

internal sealed class ResetPasswordRequestValidator : AbstractValidator<ResetPasswordRequest>
{
    public ResetPasswordRequestValidator()
    {
        RuleFor(r => r.Token).NotEmpty().WithMessage("Token ausente.");
        RuleFor(r => r.NewPassword).NotEmpty().WithMessage("Informe a nova senha.");
    }
}

internal sealed class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordRequestValidator()
    {
        RuleFor(r => r.CurrentPassword).NotEmpty().WithMessage("Informe a senha atual.").MaximumLength(1024);
        RuleFor(r => r.NewPassword).NotEmpty().WithMessage("Informe a nova senha.");
    }
}

/// <summary>AUTH-004.FR-01–03: always 202; a reset link only for active or pending accounts.</summary>
internal sealed class ForgotPasswordHandler(
    IdentityDbContext db,
    IUnitOfWork unitOfWork,
    IIdGenerator ids,
    TimeProvider clock,
    IEmailOutbox emails,
    IRateLimitGate rateLimits)
{
    public static readonly AcceptedResponse Accepted =
        AcceptedResponse.Of("Se houver uma conta com este e-mail, enviaremos instruções para redefinir a senha.");

    public async Task<IResult> HandleAsync(ForgotPasswordRequest request, CancellationToken cancellationToken)
    {
        var normalized = EmailAddress.Normalize(request.Email!);
        var user = await db.Users.SingleOrDefaultAsync(
            u => u.EmailNormalized == normalized && u.Status != UserStatus.Deleted, cancellationToken);
        if (user is null || rateLimits.TryAcquire(RateLimitPolicies.EmailTarget, normalized) is not null)
        {
            return TypedResults.Accepted((string?)null, Accepted);
        }

        var now = clock.GetUtcNow();
        await db.UserTokens
            .Where(t => t.UserId == user.Id && t.Purpose == UserTokenPurpose.PasswordReset && t.ConsumedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.ConsumedAt, now), cancellationToken);
        var (token, hash) = SecureToken.Generate();
        db.UserTokens.Add(UserToken.Create(ids.NewId(), user.Id, UserTokenPurpose.PasswordReset, hash, now));
        emails.Enqueue(new PasswordResetEmail(user.Email, user.DisplayName, token));
        await unitOfWork.CommitAsync(cancellationToken);
        return TypedResults.Accepted((string?)null, Accepted);
    }
}

/// <summary>AUTH-004.FR-05–08: new password, new security stamp, all sessions revoked, pending account verified.</summary>
internal sealed class ResetPasswordHandler(
    IdentityDbContext db,
    IUnitOfWork unitOfWork,
    PasswordHashing hashing,
    TimeProvider clock,
    SessionIssuer sessions,
    SessionValidator sessionValidator,
    IEmailOutbox emails,
    IAuditLog audit)
{
    public async Task<IResult> HandleAsync(ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var hash = SecureToken.HashOf(request.Token);
        var token = hash is null ? null : await db.UserTokens.SingleOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);
        if (token is null || token.Purpose != UserTokenPurpose.PasswordReset || !token.IsUsable(now))
        {
            return IdentityErrors.TokenInvalid.ToProblem();
        }

        var user = await db.Users.SingleAsync(u => u.Id == token.UserId, cancellationToken);
        var violations = PasswordPolicy.Validate(request.NewPassword!, user.EmailNormalized).ToList();
        if (violations.Count == 0 && user.PasswordHash is not null && hashing.Verify(user.PasswordHash, request.NewPassword!) != PasswordCheck.Failed)
        {
            violations.Add(PasswordViolation.SameAsCurrent);
        }

        if (violations.Count > 0)
        {
            return IdentityErrors.PasswordPolicy(violations, "newPassword").ToProblem();
        }

        var consumed = await db.UserTokens
            .Where(t => t.Id == token.Id && t.ConsumedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.ConsumedAt, now), cancellationToken);
        if (consumed != 1)
        {
            return IdentityErrors.TokenInvalid.ToProblem();
        }

        var actor = AuditActor.User(user.Id, user.DisplayName);
        await unitOfWork.SetUserAsync(user.Id, cancellationToken);
        user.SetPassword(hashing.Hash(request.NewPassword!), now);
        if (user.MarkEmailVerified(now)) // AUTH-004.FR-07: possession of the mailbox is proven
        {
            audit.RecordUserEvent(AuditActions.UserEmailVerified, user.Id, actor, user.Id.ToString(),
                new Dictionary<string, object?> { ["via"] = "password_reset" });
        }

        var revoked = await sessions.RevokeAllAsync(user.Id, SessionRevokeReason.PasswordReset, keep: null, cancellationToken);
        audit.RecordUserEvent(AuditActions.UserPasswordReset, user.Id, actor, user.Id.ToString(),
            new Dictionary<string, object?> { ["sessionsRevoked"] = revoked.Count });
        emails.Enqueue(new PasswordChangedEmail(user.Email, user.DisplayName));
        await unitOfWork.CommitAsync(cancellationToken);
        foreach (var sessionId in revoked)
        {
            sessionValidator.Evict(sessionId);
        }

        return TypedResults.NoContent();
    }
}

/// <summary>AUTH-004.FR-09–11: requires the current password; revokes the other sessions and rotates the current one.</summary>
internal sealed class ChangePasswordHandler(
    IdentityDbContext db,
    IUnitOfWork unitOfWork,
    PasswordHashing hashing,
    TimeProvider clock,
    ICurrentUser currentUser,
    SessionIssuer sessions,
    SessionValidator sessionValidator,
    IEmailOutbox emails,
    IAuditLog audit)
{
    public async Task<IResult> HandleAsync(ChangePasswordRequest request, HttpContext http, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        var sessionId = currentUser.SessionId;
        var user = await db.Users.SingleAsync(u => u.Id == userId, cancellationToken);
        if (user.PasswordHash is null)
        {
            return IdentityErrors.PasswordNotSet.ToProblem();
        }

        var now = clock.GetUtcNow();
        var actor = AuditActor.User(user.Id, user.DisplayName);
        await unitOfWork.SetUserAsync(user.Id, cancellationToken);
        if (hashing.Verify(user.PasswordHash, request.CurrentPassword!) == PasswordCheck.Failed)
        {
            // AUTH-004 §8: counts as a failure for the lockout of AUTH-007.
            var failure = user.RegisterFailedLogin(now);
            audit.RecordUserEvent(AuditActions.UserLoginFailed, user.Id, actor, user.Id.ToString(),
                new Dictionary<string, object?> { ["reason"] = "invalid_password", ["failedCount"] = failure.FailedCount });
            if (failure.LockedNow)
            {
                IdentityMetrics.Lockout();
                audit.RecordUserEvent(AuditActions.UserLockedOut, user.Id, actor, user.Id.ToString(),
                    new Dictionary<string, object?> { ["until"] = failure.LockedUntil, ["lockoutCount"] = failure.LockoutCount });
            }

            await unitOfWork.CommitAsync(cancellationToken);
            return IdentityErrors.CurrentPasswordInvalid.ToProblem();
        }

        var violations = PasswordPolicy.Validate(request.NewPassword!, user.EmailNormalized).ToList();
        if (violations.Count == 0 && hashing.Verify(user.PasswordHash, request.NewPassword!) != PasswordCheck.Failed)
        {
            violations.Add(PasswordViolation.SameAsCurrent);
        }

        if (violations.Count > 0)
        {
            return IdentityErrors.PasswordPolicy(violations, "newPassword").ToProblem();
        }

        user.SetPassword(hashing.Hash(request.NewPassword!), now);
        var revoked = await sessions.RevokeAllAsync(user.Id, SessionRevokeReason.PasswordChanged, keep: sessionId, cancellationToken);
        var current = await db.Sessions.SingleAsync(s => s.Id == sessionId, cancellationToken);
        var rotated = await sessions.RotateAsync(current, cancellationToken);
        audit.RecordUserEvent(AuditActions.UserPasswordChanged, user.Id, actor, user.Id.ToString(),
            new Dictionary<string, object?> { ["sessionsRevoked"] = revoked.Count });
        emails.Enqueue(new PasswordChangedEmail(user.Email, user.DisplayName));
        await unitOfWork.CommitAsync(cancellationToken);
        foreach (var revokedId in revoked)
        {
            sessionValidator.Evict(revokedId);
        }

        sessions.WriteCookies(http.Response, rotated);
        return TypedResults.NoContent();
    }
}
