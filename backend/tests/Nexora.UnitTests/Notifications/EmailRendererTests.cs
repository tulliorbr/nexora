using Nexora.Modules.Notifications.Contracts;
using Nexora.Modules.Notifications.Infrastructure.Email;

namespace Nexora.UnitTests.Notifications;

/// <summary>pt-BR templates: links with the token in the fragment and HTML-encoded user values.</summary>
public sealed class EmailRendererTests
{
    [Fact]
    public void Verification_email_links_to_the_spa_with_the_token_in_the_fragment()
    {
        var message = EmailRenderer.Render(new VerifyEmailEmail("ana@exemplo.com", "Ana", "abc_DEF-123"), "https://localhost:5173/");

        message.To.ShouldBe("ana@exemplo.com");
        message.Template.ShouldBe("verify-email");
        message.Subject.ShouldBe("Confirme seu e-mail no Nexora");
        message.TextBody.ShouldContain("https://localhost:5173/verify-email#token=abc_DEF-123");
        message.HtmlBody.ShouldNotBeNull().ShouldContain("lang=\"pt-BR\"");
    }

    [Fact]
    public void User_provided_names_are_html_encoded()
    {
        var message = EmailRenderer.Render(new PasswordChangedEmail("a@b.com", "<script>alert(1)</script>"), "https://x");

        message.HtmlBody.ShouldNotBeNull().ShouldNotContain("<script>");
        message.HtmlBody.ShouldContain("&lt;script&gt;");
    }

    [Fact]
    public void Lockout_email_shows_the_unlock_time_in_brasilia()
    {
        var message = EmailRenderer.Render(
            new AccountLockedEmail("a@b.com", "A", new DateTimeOffset(2026, 12, 1, 15, 0, 0, TimeSpan.Zero)), "https://x");

        message.TextBody.ShouldContain("01/12/2026 às 12:00");
    }
}
