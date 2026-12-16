using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Nexora.BuildingBlocks.Http;
using Nexora.BuildingBlocks.Ids;
using Nexora.BuildingBlocks.Persistence;
using Nexora.BuildingBlocks.RateLimiting;
using Nexora.Modules.Audit.Contracts;
using Nexora.Modules.Identity.Domain;
using Nexora.Modules.Identity.Infrastructure;
using Nexora.Modules.Notifications.Contracts;
using Npgsql;

namespace Nexora.Modules.Identity.Application;

internal sealed record SignupRequest(string? DisplayName, string? Email, string? Password, bool AcceptTerms, string? TermsVersion);

internal sealed class SignupRequestValidator : AbstractValidator<SignupRequest>
{
    public SignupRequestValidator(IOptions<TermsOptions> terms)
    {
        RuleFor(r => r.DisplayName)
            .Must(n => n is not null && n.Trim().Length is >= 1 and <= 100).WithMessage("Informe um nome de 1 a 100 caracteres.")
            .Must(n => n is null || !n.Any(char.IsControl)).WithMessage("O nome contém caracteres inválidos.");
        RuleFor(r => r.Email).Must(EmailAddress.IsValid).WithMessage("Informe um e-mail válido.");
        RuleFor(r => r.Password).NotEmpty().WithMessage("Informe uma senha.");
        RuleFor(r => r.AcceptTerms).Equal(true).WithMessage("É necessário aceitar os termos de uso.");
        RuleFor(r => r.TermsVersion)
            .Equal(terms.Value.CurrentVersion).WithMessage("Os termos foram atualizados. Recarregue a página e revise-os.");
    }
}

/// <summary>AUTH-001: uniform 202 for new, active and pending e-mails; the hash is always computed (NFR-SEC-07).</summary>
internal sealed class SignupHandler(
    IdentityDbContext db,
    IUnitOfWork unitOfWork,
    PasswordHashing hashing,
    IIdGenerator ids,
    TimeProvider clock,
    IEmailOutbox emails,
    IAuditLog audit,
    IRateLimitGate rateLimits)
{
    public static readonly AcceptedResponse Accepted =
        AcceptedResponse.Of("Se o e-mail puder ser usado, você receberá instruções em instantes.");

    public async Task<IResult> HandleAsync(SignupRequest request, CancellationToken cancellationToken)
    {
        var email = request.Email!.Trim();
        var normalized = EmailAddress.Normalize(email);
        var displayName = request.DisplayName!.Trim();
        var violations = PasswordPolicy.Validate(request.Password!, normalized);
        if (violations.Count > 0)
        {
            return IdentityErrors.PasswordPolicy(violations).ToProblem();
        }

        var passwordHash = hashing.Hash(request.Password!); // computed in all three cases (uniform timing)
        var now = clock.GetUtcNow();
        var existing = await db.Users.SingleOrDefaultAsync(u => u.EmailNormalized == normalized, cancellationToken);

        if (existing is null)
        {
            var user = User.CreatePending(ids.NewId(), email, displayName, passwordHash, request.TermsVersion!, now);
            db.Users.Add(user);
            try
            {
                await db.SaveChangesAsync(cancellationToken); // savepoint: a concurrent winner makes this fail cleanly
                await unitOfWork.SetUserAsync(user.Id, cancellationToken);
                IssueVerification(user, now);
                audit.RecordUserEvent(AuditActions.UserSignedUp, user.Id, AuditActor.User(user.Id, user.DisplayName),
                    user.Id.ToString(), new Dictionary<string, object?> { ["method"] = "password" });
                await unitOfWork.CommitAsync(cancellationToken);
                return TypedResults.Accepted((string?)null, Accepted);
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                // AUTH-001 §8: the loser of a concurrent sign-up is handled as an existing account (A2), never a 500.
                db.ChangeTracker.Clear();
                existing = await db.Users.SingleAsync(u => u.EmailNormalized == normalized, cancellationToken);
            }
        }

        if (existing.Status == UserStatus.PendingVerification)
        {
            existing.ReplacePendingRegistration(email, displayName, passwordHash, request.TermsVersion!, now);
            await InvalidateVerificationTokensAsync(existing.Id, now, cancellationToken);
            if (rateLimits.TryAcquire(RateLimitPolicies.EmailTarget, normalized) is null)
            {
                IssueVerification(existing, now);
            }
        }
        else if (existing.Status == UserStatus.Active && rateLimits.TryAcquire(RateLimitPolicies.EmailTarget, normalized) is null)
        {
            emails.Enqueue(new SignupAttemptEmail(existing.Email, existing.DisplayName));
        }

        await unitOfWork.CommitAsync(cancellationToken);
        return TypedResults.Accepted((string?)null, Accepted);
    }

    private void IssueVerification(User user, DateTimeOffset now)
    {
        var (token, hash) = SecureToken.Generate();
        db.UserTokens.Add(UserToken.Create(ids.NewId(), user.Id, UserTokenPurpose.EmailVerification, hash, now));
        emails.Enqueue(new VerifyEmailEmail(user.Email, user.DisplayName, token));
    }

    private Task<int> InvalidateVerificationTokensAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken) =>
        db.UserTokens
            .Where(t => t.UserId == userId && t.Purpose == UserTokenPurpose.EmailVerification && t.ConsumedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.ConsumedAt, now), cancellationToken);
}
