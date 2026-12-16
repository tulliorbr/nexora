using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Nexora.BuildingBlocks.Http;
using Nexora.BuildingBlocks.Ids;
using Nexora.BuildingBlocks.Persistence;
using Nexora.BuildingBlocks.RateLimiting;
using Nexora.Modules.Audit.Contracts;
using Nexora.Modules.Identity.Domain;
using Nexora.Modules.Identity.Infrastructure;
using Nexora.Modules.Notifications.Contracts;

namespace Nexora.Modules.Identity.Application;

internal sealed record VerifyEmailRequest(string? Token);

internal sealed record VerifyEmailResponse(string Status);

internal sealed record ResendVerificationRequest(string? Email);

internal sealed class VerifyEmailRequestValidator : AbstractValidator<VerifyEmailRequest>
{
    public VerifyEmailRequestValidator() => RuleFor(r => r.Token).NotEmpty().WithMessage("Token ausente.");
}

internal sealed class ResendVerificationRequestValidator : AbstractValidator<ResendVerificationRequest>
{
    public ResendVerificationRequestValidator() =>
        RuleFor(r => r.Email).Must(EmailAddress.IsValid).WithMessage("Informe um e-mail válido.");
}

/// <summary>AUTH-002: token confirmation by POST, single use, no session created.</summary>
internal sealed class VerifyEmailHandler(IdentityDbContext db, IUnitOfWork unitOfWork, TimeProvider clock, IAuditLog audit)
{
    public async Task<IResult> HandleAsync(VerifyEmailRequest request, CancellationToken cancellationToken)
    {
        var hash = SecureToken.HashOf(request.Token);
        if (hash is null)
        {
            return IdentityErrors.TokenInvalid.ToProblem();
        }

        var token = await db.UserTokens.SingleOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);
        if (token is null || token.Purpose != UserTokenPurpose.EmailVerification)
        {
            return IdentityErrors.TokenInvalid.ToProblem();
        }

        var user = await db.Users.SingleAsync(u => u.Id == token.UserId, cancellationToken);
        if (user.CanSignIn)
        {
            return TypedResults.Ok(new VerifyEmailResponse("already_verified")); // FR-08: idempotent, no side effects
        }

        var now = clock.GetUtcNow();
        if (!token.IsUsable(now) || !await TryConsumeAsync(token.Id, now, cancellationToken))
        {
            return IdentityErrors.TokenInvalid.ToProblem();
        }

        user.MarkEmailVerified(now);
        await unitOfWork.SetUserAsync(user.Id, cancellationToken);
        audit.RecordUserEvent(AuditActions.UserEmailVerified, user.Id, AuditActor.User(user.Id, user.DisplayName),
            user.Id.ToString(), new Dictionary<string, object?> { ["via"] = "token" });
        await unitOfWork.CommitAsync(cancellationToken);
        return TypedResults.Ok(new VerifyEmailResponse("verified"));
    }

    /// <summary>Conditional consumption: of two concurrent confirmations exactly one wins (AUTH-002.AC-09).</summary>
    private async Task<bool> TryConsumeAsync(Guid tokenId, DateTimeOffset now, CancellationToken cancellationToken) =>
        await db.UserTokens
            .Where(t => t.Id == tokenId && t.ConsumedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.ConsumedAt, now), cancellationToken) == 1;
}

/// <summary>AUTH-002.FR-06/FR-07: always 202; only pending accounts get a new link, limited to 1/min and 5/day.</summary>
internal sealed class ResendVerificationHandler(
    IdentityDbContext db,
    IUnitOfWork unitOfWork,
    IIdGenerator ids,
    TimeProvider clock,
    IEmailOutbox emails,
    IRateLimitGate rateLimits)
{
    public const int PerMinute = 1;
    public const int PerDay = 5;

    public static readonly AcceptedResponse Accepted =
        AcceptedResponse.Of("Se houver uma conta aguardando confirmação, enviaremos um novo e-mail.");

    public async Task<IResult> HandleAsync(ResendVerificationRequest request, CancellationToken cancellationToken)
    {
        var normalized = EmailAddress.Normalize(request.Email!);
        var now = clock.GetUtcNow();
        var user = await db.Users.SingleOrDefaultAsync(
            u => u.EmailNormalized == normalized && u.Status == UserStatus.PendingVerification, cancellationToken);
        if (user is null)
        {
            return TypedResults.Accepted((string?)null, Accepted);
        }

        var issued = db.UserTokens.Where(t => t.UserId == user.Id && t.Purpose == UserTokenPurpose.EmailVerification);
        var lastMinute = await issued.CountAsync(t => t.CreatedAt > now.AddMinutes(-1), cancellationToken);
        var lastDay = await issued.CountAsync(t => t.CreatedAt > now.AddDays(-1), cancellationToken);
        if (lastMinute >= PerMinute || lastDay >= PerDay || rateLimits.TryAcquire(RateLimitPolicies.EmailTarget, normalized) is not null)
        {
            return TypedResults.Accepted((string?)null, Accepted); // limited: same answer, nothing sent
        }

        await issued.Where(t => t.ConsumedAt == null).ExecuteUpdateAsync(s => s.SetProperty(t => t.ConsumedAt, now), cancellationToken);
        var (token, hash) = SecureToken.Generate();
        db.UserTokens.Add(UserToken.Create(ids.NewId(), user.Id, UserTokenPurpose.EmailVerification, hash, now));
        emails.Enqueue(new VerifyEmailEmail(user.Email, user.DisplayName, token));
        await unitOfWork.CommitAsync(cancellationToken);
        return TypedResults.Accepted((string?)null, Accepted);
    }
}
