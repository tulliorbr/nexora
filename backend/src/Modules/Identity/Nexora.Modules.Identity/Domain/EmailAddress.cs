using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Nexora.Modules.Identity.Domain;

/// <summary>E-mail rules: pragmatic format check (AUTH-001.BR-03) and normalization for comparison (BR-14).</summary>
internal static partial class EmailAddress
{
    public const int MaxLength = 254;

    /// <summary>Trim + Unicode NFC + lower case (invariant). Dots and <c>+tag</c> are preserved (BR-14).</summary>
    public static string Normalize(string email)
    {
        ArgumentNullException.ThrowIfNull(email);
        return email.Trim().Normalize(NormalizationForm.FormC).ToLower(CultureInfo.InvariantCulture);
    }

    public static bool IsValid(string? email) =>
        !string.IsNullOrWhiteSpace(email) && email.Trim().Length <= MaxLength && Pattern().IsMatch(email.Trim());

    [GeneratedRegex(@"^[^\s@]+@[^\s@]+\.[^\s@.]{2,}$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex Pattern();
}
