namespace Nexora.Modules.Identity.Domain;

internal enum UserStatus
{
    PendingVerification,
    Active,
    Deleted,
}

/// <summary>Outcome of a failed password attempt (AUTH-007.FR-02/FR-03).</summary>
internal readonly record struct LoginFailure(int FailedCount, bool LockedNow, DateTimeOffset? LockedUntil, int LockoutCount, bool NotifyOwner);

/// <summary>Account (specs/05-data-model §3.1). The <c>identity</c> schema is our own (ADR-002).</summary>
internal sealed class User
{
    private User()
    {
    }

    public Guid Id { get; private set; }

    public string Email { get; private set; } = string.Empty;

    public string EmailNormalized { get; private set; } = string.Empty;

    public bool EmailVerified { get; private set; }

    public string? PasswordHash { get; private set; }

    public string DisplayName { get; private set; } = string.Empty;

    public string SecurityStamp { get; private set; } = string.Empty;

    public UserStatus Status { get; private set; }

    public int FailedLoginCount { get; private set; }

    public DateTimeOffset? LockoutEnd { get; private set; }

    public int LockoutCount { get; private set; }

    public DateTimeOffset? LockoutNotifiedAt { get; private set; }

    public string TermsVersion { get; private set; } = string.Empty;

    public DateTimeOffset TermsAcceptedAt { get; private set; }

    public Guid? LastActiveOrganizationId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public bool CanSignIn => Status == UserStatus.Active && EmailVerified;

    public static User CreatePending(
        Guid id, string email, string displayName, string passwordHash, string termsVersion, DateTimeOffset now) =>
        new()
        {
            Id = id,
            Email = email.Trim(),
            EmailNormalized = EmailAddress.Normalize(email),
            DisplayName = displayName,
            PasswordHash = passwordHash,
            SecurityStamp = NewStamp(),
            Status = UserStatus.PendingVerification,
            TermsVersion = termsVersion,
            TermsAcceptedAt = now,
            CreatedAt = now,
            UpdatedAt = now,
        };

    /// <summary>AUTH-001.FR-05: a new sign-up for a pending account replaces its data (mitigates account pre-hijacking).</summary>
    public void ReplacePendingRegistration(string email, string displayName, string passwordHash, string termsVersion, DateTimeOffset now)
    {
        if (Status != UserStatus.PendingVerification)
        {
            throw new InvalidOperationException("Only pending accounts can be replaced.");
        }

        Email = email.Trim();
        DisplayName = displayName;
        PasswordHash = passwordHash;
        SecurityStamp = NewStamp();
        TermsVersion = termsVersion;
        TermsAcceptedAt = now;
        UpdatedAt = now;
    }

    /// <summary>Returns <c>false</c> when the e-mail was already verified (idempotent).</summary>
    public bool MarkEmailVerified(DateTimeOffset now)
    {
        if (EmailVerified && Status == UserStatus.Active)
        {
            return false;
        }

        EmailVerified = true;
        Status = UserStatus.Active;
        UpdatedAt = now;
        return true;
    }

    public bool IsLockedOut(DateTimeOffset now) => LockoutEnd is { } end && end > now;

    public LoginFailure RegisterFailedLogin(DateTimeOffset now)
    {
        FailedLoginCount++;
        UpdatedAt = now;
        if (FailedLoginCount < LockoutPolicy.FailureThreshold)
        {
            return new LoginFailure(FailedLoginCount, false, null, LockoutCount, false);
        }

        var failed = FailedLoginCount;
        LockoutCount++;
        LockoutEnd = now + LockoutPolicy.Duration(LockoutCount);
        FailedLoginCount = 0;
        var notify = LockoutNotifiedAt is null || now - LockoutNotifiedAt.Value >= LockoutPolicy.NotificationWindow;
        if (notify)
        {
            LockoutNotifiedAt = now;
        }

        return new LoginFailure(failed, true, LockoutEnd, LockoutCount, notify);
    }

    public void RegisterSuccessfulLogin(DateTimeOffset now)
    {
        if (FailedLoginCount == 0 && LockoutCount == 0 && LockoutEnd is null)
        {
            return;
        }

        ResetLockout();
        UpdatedAt = now;
    }

    public void RehashPassword(string passwordHash, DateTimeOffset now)
    {
        PasswordHash = passwordHash;
        UpdatedAt = now;
    }

    /// <summary>Sets a new password (reset or change): new security stamp and lockout counters cleared (AUTH-004/007).</summary>
    public void SetPassword(string passwordHash, DateTimeOffset now)
    {
        PasswordHash = passwordHash;
        SecurityStamp = NewStamp();
        ResetLockout();
        UpdatedAt = now;
    }

    private void ResetLockout()
    {
        FailedLoginCount = 0;
        LockoutCount = 0;
        LockoutEnd = null;
    }

    private static string NewStamp() => Guid.NewGuid().ToString("N");
}
