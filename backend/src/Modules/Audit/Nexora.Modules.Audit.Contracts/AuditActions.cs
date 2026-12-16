namespace Nexora.Modules.Audit.Contracts;

/// <summary>
/// Audit action catalog (AUD-001 §5.1). Actions are added as their features are implemented; every action must have
/// an integration test that executes it (AUD-001.AC-07) and be documented in the spec.
/// </summary>
public static class AuditActions
{
    public static readonly AuditAction UserSignedUp = User("user.signed_up", "user", "method");
    public static readonly AuditAction UserEmailVerified = User("user.email_verified", "user", "via");
    public static readonly AuditAction UserLoggedIn = User("user.logged_in", "session", "method", "deviceLabel");
    public static readonly AuditAction UserLoginFailed = User("user.login_failed", "user", "reason", "failedCount");
    public static readonly AuditAction UserLockedOut = User("user.locked_out", "user", "until", "lockoutCount");
    public static readonly AuditAction UserLoggedOut = User("user.logged_out", "session");
    public static readonly AuditAction UserPasswordReset = User("user.password_reset", "user", "sessionsRevoked");
    public static readonly AuditAction UserPasswordChanged = User("user.password_changed", "user", "sessionsRevoked");
    public static readonly AuditAction UserSessionRevoked = User("user.session_revoked", "session", "reason");

    public static IReadOnlyList<AuditAction> All { get; } =
    [
        UserSignedUp, UserEmailVerified, UserLoggedIn, UserLoginFailed, UserLockedOut, UserLoggedOut,
        UserPasswordReset, UserPasswordChanged, UserSessionRevoked,
    ];

    private static AuditAction User(string name, string resourceType, params string[] metadata) =>
        new(name, AuditScope.User, resourceType, new HashSet<string>(metadata, StringComparer.Ordinal));
}
