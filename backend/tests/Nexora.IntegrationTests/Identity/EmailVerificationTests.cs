using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Nexora.TestKit;
using static Nexora.IntegrationTests.Identity.IdentityTestHelpers;

namespace Nexora.IntegrationTests.Identity;

/// <summary>AUTH-002 (e-mail verification and resend).</summary>
public sealed class EmailVerificationTests(PostgresFixture postgres) : IAsyncLifetime
{
    private readonly TestApiFactory _factory = new(postgres);

    public async ValueTask InitializeAsync() => await postgres.ResetAsync();

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    [Fact] // AUTH-002.AC-01
    public async Task Valid_token_activates_account_without_creating_a_session()
    {
        using var browser = await _factory.CreateBrowserAsync(Ct);
        await browser.SignupAsync("ana@exemplo.com");
        var token = await LatestTokenAsync(postgres, "ana@exemplo.com", "verify-email");

        var response = await browser.PostJsonAsync("/api/v1/auth/email/verify", new { token });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("status").GetString().ShouldBe("verified");
        (await ScalarAsync<string>(postgres, "SELECT status || ':' || email_verified FROM identity.users")).ShouldBe("Active:true");
        (await ScalarAsync<long>(postgres, "SELECT count(*) FROM identity.user_tokens WHERE consumed_at IS NOT NULL")).ShouldBe(1);
        response.SetCookieHeaders().ShouldNotContain(c => c.StartsWith("__Host-nx_at", StringComparison.Ordinal));
        (await AuditCountAsync(postgres, "user.email_verified", "ana@exemplo.com")).ShouldBe(1);
    }

    [Fact] // AUTH-002.AC-02
    public async Task Token_older_than_24_hours_is_invalid()
    {
        using var browser = await _factory.CreateBrowserAsync(Ct);
        await browser.SignupAsync("bia@exemplo.com");
        var token = await LatestTokenAsync(postgres, "bia@exemplo.com", "verify-email");
        _factory.Clock.Advance(TimeSpan.FromHours(24) + TimeSpan.FromSeconds(1));

        var response = await browser.PostJsonAsync("/api/v1/auth/email/verify", new { token });

        (await response.CodeAsync()).ShouldBe("auth.token_invalid");
        (await ScalarAsync<string>(postgres, "SELECT status FROM identity.users")).ShouldBe("PendingVerification");
    }

    [Fact] // AUTH-002.AC-03, FR-08
    public async Task Reusing_a_token_of_an_active_account_is_an_idempotent_success()
    {
        using var browser = await _factory.CreateBrowserAsync(Ct);
        await browser.SignupAsync("caio@exemplo.com");
        var token = await LatestTokenAsync(postgres, "caio@exemplo.com", "verify-email");
        await browser.PostJsonAsync("/api/v1/auth/email/verify", new { token });

        var again = await browser.PostJsonAsync("/api/v1/auth/email/verify", new { token });

        again.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await again.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("status").GetString().ShouldBe("already_verified");
        (await AuditCountAsync(postgres, "user.email_verified", "caio@exemplo.com")).ShouldBe(1);
    }

    [Fact] // AUTH-002.AC-04
    public async Task Resend_invalidates_the_old_token()
    {
        using var browser = await _factory.CreateBrowserAsync(Ct);
        await browser.SignupAsync("dora@exemplo.com");
        var oldToken = await LatestTokenAsync(postgres, "dora@exemplo.com", "verify-email");
        _factory.Clock.Advance(TimeSpan.FromMinutes(2));

        (await browser.PostJsonAsync("/api/v1/auth/email/resend", new { email = "dora@exemplo.com" })).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        var newToken = await LatestTokenAsync(postgres, "dora@exemplo.com", "verify-email");

        (await (await browser.PostJsonAsync("/api/v1/auth/email/verify", new { token = oldToken })).CodeAsync()).ShouldBe("auth.token_invalid");
        (await browser.PostJsonAsync("/api/v1/auth/email/verify", new { token = newToken })).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact] // AUTH-002.AC-05
    public async Task Password_reset_token_cannot_verify_email()
    {
        using var browser = await _factory.CreateBrowserAsync(Ct);
        await browser.SignupAsync("eva@exemplo.com");
        await browser.PostJsonAsync("/api/v1/auth/password/forgot", new { email = "eva@exemplo.com" });
        var resetToken = await LatestTokenAsync(postgres, "eva@exemplo.com", "password-reset");

        var response = await browser.PostJsonAsync("/api/v1/auth/email/verify", new { token = resetToken });

        (await response.CodeAsync()).ShouldBe("auth.token_invalid");
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-token")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")] // well-formed, unknown
    public async Task Malformed_or_unknown_tokens_are_invalid(string token)
    {
        using var browser = await _factory.CreateBrowserAsync(Ct);

        var response = await browser.PostJsonAsync("/api/v1/auth/email/verify", new { token });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.CodeAsync()).ShouldBeOneOf("auth.token_invalid", "validation.failed");
    }

    [Fact] // AUTH-002.AC-06
    public async Task Resend_is_uniform_and_only_sends_to_pending_accounts()
    {
        await CreateVerifiedUserAsync(_factory, postgres, "ativo@exemplo.com");
        using var browser = await _factory.CreateBrowserAsync(Ct);
        await browser.SignupAsync("pendente@exemplo.com");
        _factory.Clock.Advance(TimeSpan.FromMinutes(2));
        var before = await ScalarAsync<long>(postgres, "SELECT count(*) FROM infra.outbox_messages");

        var bodies = new List<string>();
        foreach (var email in new[] { "inexistente@exemplo.com", "ativo@exemplo.com", "pendente@exemplo.com" })
        {
            var response = await browser.PostJsonAsync("/api/v1/auth/email/resend", new { email });
            response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
            bodies.Add(await response.Content.ReadAsStringAsync(Ct));
        }

        bodies.Distinct().ShouldHaveSingleItem();
        (await ScalarAsync<long>(postgres, "SELECT count(*) FROM infra.outbox_messages")).ShouldBe(before + 1);
        (await EmailBodiesAsync(postgres, "pendente@exemplo.com", "verify-email")).Count.ShouldBe(2);
    }

    [Fact] // AUTH-002.AC-07
    public async Task Second_resend_within_a_minute_sends_nothing()
    {
        using var browser = await _factory.CreateBrowserAsync(Ct);
        await browser.SignupAsync("gil@exemplo.com");
        _factory.Clock.Advance(TimeSpan.FromMinutes(2));
        await browser.PostJsonAsync("/api/v1/auth/email/resend", new { email = "gil@exemplo.com" });
        _factory.Clock.Advance(TimeSpan.FromSeconds(30));

        var response = await browser.PostJsonAsync("/api/v1/auth/email/resend", new { email = "gil@exemplo.com" });

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        (await EmailBodiesAsync(postgres, "gil@exemplo.com", "verify-email")).Count.ShouldBe(2); // signup + first resend
    }

    [Fact] // AUTH-002.AC-09
    public async Task Parallel_confirmations_of_the_same_token_have_exactly_one_winner()
    {
        using var browser = await _factory.CreateBrowserAsync(Ct);
        await browser.SignupAsync("hugo@exemplo.com");
        var token = await LatestTokenAsync(postgres, "hugo@exemplo.com", "verify-email");
        var browsers = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => _factory.CreateBrowserAsync(Ct)));

        var responses = await Task.WhenAll(browsers.Select(b => b.PostJsonAsync("/api/v1/auth/email/verify", new { token })));

        var statuses = new List<string>();
        foreach (var response in responses.Where(r => r.IsSuccessStatusCode))
        {
            statuses.Add((await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("status").GetString()!);
        }

        statuses.Count(s => s == "verified").ShouldBe(1);
        (await AuditCountAsync(postgres, "user.email_verified", "hugo@exemplo.com")).ShouldBe(1);
        foreach (var b in browsers)
        {
            b.Dispose();
        }
    }
}
