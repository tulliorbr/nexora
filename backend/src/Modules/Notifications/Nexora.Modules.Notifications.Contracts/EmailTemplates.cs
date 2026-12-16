namespace Nexora.Modules.Notifications.Contracts;

/// <summary>A transactional e-mail. Notifications renders it (pt-BR) and enqueues it in the outbox of the current
/// unit of work, so it is sent only if the business transaction commits (ADR-007).</summary>
public abstract record EmailTemplate(string To, string DisplayName);

/// <summary>AUTH-002: link to confirm the e-mail address (token in the URL fragment).</summary>
public sealed record VerifyEmailEmail(string To, string DisplayName, string Token) : EmailTemplate(To, DisplayName);

/// <summary>AUTH-001.FR-04: someone tried to sign up with an e-mail that already has an active account.</summary>
public sealed record SignupAttemptEmail(string To, string DisplayName) : EmailTemplate(To, DisplayName);

/// <summary>AUTH-004: link to reset the password (token in the URL fragment).</summary>
public sealed record PasswordResetEmail(string To, string DisplayName, string Token) : EmailTemplate(To, DisplayName);

/// <summary>AUTH-004.FR-08: the password was changed or reset.</summary>
public sealed record PasswordChangedEmail(string To, string DisplayName) : EmailTemplate(To, DisplayName);

/// <summary>AUTH-007.FR-03: the account was temporarily locked after repeated failures.</summary>
public sealed record AccountLockedEmail(string To, string DisplayName, DateTimeOffset LockedUntil) : EmailTemplate(To, DisplayName);

public interface IEmailOutbox
{
    void Enqueue(EmailTemplate email);
}
