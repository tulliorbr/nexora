using System.ComponentModel.DataAnnotations;

namespace Nexora.Modules.Identity.Infrastructure;

internal sealed class PasswordHashingOptions
{
    public const string SectionName = "Identity:Password";

    /// <summary>PBKDF2-HMAC-SHA512 iterations (NFR-SEC-05: ≥ 210 000). Lower values are accepted only in the Test environment.</summary>
    public int Iterations { get; set; } = 210_000;
}

internal sealed class TermsOptions
{
    public const string SectionName = "Identity:Terms";

    [Required]
    public string CurrentVersion { get; set; } = "2026-12";
}

internal sealed class JwtOptions
{
    public const string SectionName = "Authentication:Jwt";

    [Required]
    public string Issuer { get; set; } = "nexora";

    [Required]
    public string Audience { get; set; } = "nexora-api";

    [Range(5, 15)]
    public int AccessTokenMinutes { get; set; } = 10;

    [MinLength(1, ErrorMessage = "Configure at least one signing key (run infra/scripts/init-env.sh or 'Nexora.Tools keys generate').")]
    public List<SigningKeyOptions> SigningKeys { get; set; } = [];
}

internal sealed class SigningKeyOptions
{
    [Required]
    public string Kid { get; set; } = string.Empty;

    /// <summary>ES256 private key (PKCS#8 PEM). Literal <c>\n</c> sequences are accepted (environment variables).</summary>
    [Required]
    public string PrivateKeyPem { get; set; } = string.Empty;

    /// <summary><c>Active</c> signs new tokens; <c>VerifyOnly</c> only validates during key rotation (AUTH-006 §12).</summary>
    public string Status { get; set; } = "Active";
}

internal sealed class SessionOptions
{
    public const string SectionName = "Authentication:Session";

    [Range(1, 365)]
    public int IdleDays { get; set; } = 14;

    [Range(1, 365)]
    public int AbsoluteDays { get; set; } = 30;

    [Range(0, 60)]
    public int RefreshGraceSeconds { get; set; } = 10;

    [Range(1, 100)]
    public int MaxActiveSessions { get; set; } = 20;

    /// <summary>How long a session status is cached by the access token validation (D-010: ≤ 30 s).</summary>
    [Range(0, 30)]
    public int RevocationCacheSeconds { get; set; } = 30;
}

internal sealed class IdentityCleanupOptions
{
    public const string SectionName = "Identity:Cleanup";

    public bool Enabled { get; set; } = true;
}
