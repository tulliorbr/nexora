using System.Text.RegularExpressions;

namespace Nexora.BuildingBlocks.Security;

/// <summary>
/// Masks personal data and secrets before they reach logs or traces (OBS-003, NFR-OBS-04).
/// E-mails become <c>a***@domain</c>; bearer/JWT-like and long opaque tokens become <c>[REDACTED]</c>.
/// </summary>
public static partial class SensitiveDataRedactor
{
    public const string Redacted = "[REDACTED]";

    public static string MaskEmail(string? email)
    {
        if (string.IsNullOrEmpty(email))
        {
            return string.Empty;
        }

        var at = email.IndexOf('@', StringComparison.Ordinal);
        return at <= 0 ? Redacted : $"{email[0]}***{email[at..]}";
    }

    public static string Redact(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var result = JwtPattern().Replace(text, Redacted);
        result = TokenParameterPattern().Replace(result, m => $"{m.Groups["name"].Value}={Redacted}");
        result = OpaqueTokenPattern().Replace(result, Redacted);
        result = EmailPattern().Replace(result, m => MaskEmail(m.Value));
        return result;
    }

    [GeneratedRegex(@"eyJ[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+\.[A-Za-z0-9_-]*")]
    private static partial Regex JwtPattern();

    [GeneratedRegex(@"(?<name>token|password|secret|code|nx_at|nx_rt)=[^&\s;""]+", RegexOptions.IgnoreCase)]
    private static partial Regex TokenParameterPattern();

    // base64url strings of 43+ chars (≥ 256 bits), the format of Nexora opaque tokens.
    [GeneratedRegex(@"(?<![A-Za-z0-9_-])[A-Za-z0-9_-]{43,}(?![A-Za-z0-9_-])")]
    private static partial Regex OpaqueTokenPattern();

    [GeneratedRegex(@"[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}")]
    private static partial Regex EmailPattern();
}
