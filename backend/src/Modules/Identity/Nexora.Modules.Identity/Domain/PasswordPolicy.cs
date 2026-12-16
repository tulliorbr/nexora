using System.Globalization;
using System.Reflection;
using System.Text;

namespace Nexora.Modules.Identity.Domain;

/// <summary>
/// AUTH-001.BR-01: 10–128 characters (any Unicode, spaces included), no composition rules, not in the bundled common
/// password list, and not containing the e-mail. The list is derived from SecLists (MIT) — see Domain/Passwords/NOTICE.md.
/// </summary>
internal static class PasswordPolicy
{
    public const int MinLength = 10;
    public const int MaxLength = 128;

    private static readonly Lazy<HashSet<string>> CommonPasswords = new(LoadCommonPasswords);

    /// <summary>Returns the violated rules (empty when the password is acceptable).</summary>
    public static IReadOnlyList<PasswordViolation> Validate(string password, string normalizedEmail)
    {
        ArgumentNullException.ThrowIfNull(password);
        var violations = new List<PasswordViolation>();
        var length = new StringInfo(password).LengthInTextElements;
        if (length < MinLength)
        {
            violations.Add(PasswordViolation.TooShort);
        }
        else if (length > MaxLength)
        {
            violations.Add(PasswordViolation.TooLong);
        }

        var comparable = password.Normalize(NormalizationForm.FormC).ToLower(CultureInfo.InvariantCulture);
        if (CommonPasswords.Value.Contains(comparable))
        {
            violations.Add(PasswordViolation.Common);
        }

        if (!string.IsNullOrEmpty(normalizedEmail) && comparable.Contains(normalizedEmail, StringComparison.Ordinal))
        {
            violations.Add(PasswordViolation.ContainsEmail);
        }

        return violations;
    }

    public static string Message(PasswordViolation violation) => violation switch
    {
        PasswordViolation.TooShort => $"A senha deve ter pelo menos {MinLength} caracteres.",
        PasswordViolation.TooLong => $"A senha deve ter no máximo {MaxLength} caracteres.",
        PasswordViolation.Common => "Esta senha é muito comum. Escolha outra.",
        PasswordViolation.ContainsEmail => "A senha não pode conter o seu e-mail.",
        PasswordViolation.SameAsCurrent => "A nova senha deve ser diferente da atual.",
        _ => throw new ArgumentOutOfRangeException(nameof(violation)),
    };

    private static HashSet<string> LoadCommonPasswords()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Nexora.Modules.Identity.CommonPasswords")
            ?? throw new InvalidOperationException("Common password list resource not found.");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var set = new HashSet<string>(StringComparer.Ordinal);
        while (reader.ReadLine() is { } line)
        {
            if (line.Length > 0)
            {
                set.Add(line);
            }
        }

        return set;
    }
}

internal enum PasswordViolation
{
    TooShort,
    TooLong,
    Common,
    ContainsEmail,
    SameAsCurrent,
}
