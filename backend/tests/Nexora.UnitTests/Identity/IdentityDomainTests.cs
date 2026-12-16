using System.Security.Cryptography;
using Nexora.Modules.Identity.Domain;

namespace Nexora.UnitTests.Identity;

/// <summary>AUTH-001.BR-01/BR-03, BR-14, AUTH-007.FR-02, AUTH-002.FR-01.</summary>
public sealed class IdentityDomainTests
{
    [Theory]
    [InlineData("  Ana@Exemplo.COM ", "ana@exemplo.com")]
    [InlineData("first.last+tag@exemplo.com", "first.last+tag@exemplo.com")] // no dot/+tag stripping (BR-14)
    [InlineData("José@exemplo.com", "josé@exemplo.com")]         // NFC
    public void Email_is_normalized_with_trim_lowercase_and_nfc(string input, string expected) =>
        EmailAddress.Normalize(input).ShouldBe(expected);

    [Theory]
    [InlineData("ana@exemplo.com", true)]
    [InlineData("ana@exemplo", false)]
    [InlineData("ana exemplo.com", false)]
    [InlineData("@exemplo.com", false)]
    [InlineData("", false)]
    public void Email_format_is_checked_pragmatically(string email, bool valid) =>
        EmailAddress.IsValid(email).ShouldBe(valid);

    [Fact]
    public void Email_longer_than_254_characters_is_invalid() =>
        EmailAddress.IsValid(new string('a', 250) + "@x.com").ShouldBeFalse();

    [Theory]
    [InlineData("abcdefghi", "TooShort")]
    [InlineData("password123", "Common")]
    [InlineData("PASSWORD123", "Common")] // case-insensitive list match
    [InlineData("meu ana@exemplo.com secreto", "ContainsEmail")]
    public void Password_policy_reports_violations(string password, string expected) =>
        PasswordPolicy.Validate(password, "ana@exemplo.com").ShouldContain(Enum.Parse<PasswordViolation>(expected));

    [Theory]
    [InlineData("zqxwvutsrp")]                     // 10 lowercase, no composition rules
    [InlineData("frase com espaços longa")]        // spaces allowed
    [InlineData("🔒🔑🔐🗝️🔓🔒🔑🔐🗝️🔓")]                   // Unicode, counted by text elements
    public void Password_policy_accepts_long_uncommon_passwords(string password) =>
        PasswordPolicy.Validate(password, "ana@exemplo.com").ShouldBeEmpty();

    [Fact]
    public void Password_longer_than_128_characters_is_rejected() =>
        PasswordPolicy.Validate(new string('x', 129) + "y", "a@b.com").ShouldContain(PasswordViolation.TooLong);

    [Theory]
    [InlineData(1, 15)]
    [InlineData(2, 30)]
    [InlineData(3, 60)]
    [InlineData(7, 960)]
    [InlineData(8, 1440)]  // capped at 24 h
    [InlineData(20, 1440)]
    public void Lockout_duration_doubles_and_is_capped(int lockoutNumber, int minutes) =>
        LockoutPolicy.Duration(lockoutNumber).ShouldBe(TimeSpan.FromMinutes(minutes));

    [Fact]
    public void Tenth_failure_locks_resets_the_counter_and_notifies_once_per_window()
    {
        var now = new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
        var user = User.CreatePending(Guid.NewGuid(), "a@b.com", "A", "hash", "2026-12", now);
        LoginFailure failure = default;
        for (var i = 0; i < 10; i++)
        {
            failure = user.RegisterFailedLogin(now);
        }

        failure.LockedNow.ShouldBeTrue();
        failure.NotifyOwner.ShouldBeTrue();
        user.IsLockedOut(now.AddMinutes(14)).ShouldBeTrue();
        user.IsLockedOut(now.AddMinutes(15).AddSeconds(1)).ShouldBeFalse();
        user.FailedLoginCount.ShouldBe(0);

        for (var i = 0; i < 10; i++)
        {
            failure = user.RegisterFailedLogin(now.AddMinutes(20));
        }

        failure.LockoutCount.ShouldBe(2);
        failure.NotifyOwner.ShouldBeFalse();
    }

    [Fact]
    public void Secure_token_is_256_bits_base64url_and_hashed_with_sha256()
    {
        var (token, hash) = SecureToken.Generate();

        token.Length.ShouldBe(43);
        token.ShouldNotContain('+');
        token.ShouldNotContain('/');
        hash.Length.ShouldBe(32);
        SecureToken.HashOf(token).ShouldBe(hash);
        SecureToken.HashOf(token).ShouldBe(SHA256.HashData(System.Buffers.Text.Base64Url.DecodeFromChars(token)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-token")]
    [InlineData("AAAA")]
    [InlineData("!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!")]
    public void Malformed_tokens_have_no_hash(string? token) => SecureToken.HashOf(token).ShouldBeNull();

    [Theory]
    [InlineData("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/140.0 Safari/537.36", "Chrome no Windows")]
    [InlineData("Mozilla/5.0 (Macintosh; Intel Mac OS X 14_0) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.0 Safari/605.1.15", "Safari no macOS")]
    [InlineData("Mozilla/5.0 (X11; Linux x86_64; rv:130.0) Gecko/20100101 Firefox/130.0", "Firefox no Linux")]
    [InlineData(null, "Dispositivo desconhecido")]
    public void Device_label_is_derived_from_the_user_agent(string? userAgent, string expected) =>
        DeviceLabel.FromUserAgent(userAgent).ShouldBe(expected);
}
