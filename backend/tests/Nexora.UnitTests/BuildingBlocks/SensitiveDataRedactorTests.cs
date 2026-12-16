using Nexora.BuildingBlocks.Security;

namespace Nexora.UnitTests.BuildingBlocks;

public sealed class SensitiveDataRedactorTests
{
    [Theory]
    [InlineData("ana@exemplo.com", "a***@exemplo.com")]
    [InlineData("", "")]
    [InlineData("invalido", "[REDACTED]")]
    public void Masks_emails(string input, string expected) =>
        SensitiveDataRedactor.MaskEmail(input).ShouldBe(expected);

    [Fact]
    public void Redacts_jwts_tokens_query_parameters_and_emails()
    {
        const string jwt = "eyJhbGciOiJFUzI1NiJ9.eyJzdWIiOiIxIn0.c2lnbmF0dXJl";
        var opaque = new string('A', 43);
        var text = $"user ana@exemplo.com cookie={jwt} url=/reset?token=abc123&x=1 refresh {opaque} password=hunter2";

        var redacted = SensitiveDataRedactor.Redact(text);

        redacted.ShouldNotContain(jwt);
        redacted.ShouldNotContain("abc123");
        redacted.ShouldNotContain(opaque);
        redacted.ShouldNotContain("hunter2");
        redacted.ShouldNotContain("ana@exemplo.com");
        redacted.ShouldContain("a***@exemplo.com");
    }
}
