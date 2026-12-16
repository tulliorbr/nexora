using System.Net;
using Nexora.TestKit;
using static Nexora.IntegrationTests.Identity.IdentityTestHelpers;

namespace Nexora.IntegrationTests.Identity;

/// <summary>AUTH-004 (forgot, reset, change password).</summary>
public sealed class PasswordTests(PostgresFixture postgres) : IAsyncLifetime
{
    private readonly TestApiFactory _factory = new(postgres);

    public async ValueTask InitializeAsync() => await postgres.ResetAsync();

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    [Fact] // AUTH-004.AC-01
    public async Task Forgot_is_uniform_and_only_existing_accounts_get_an_email()
    {
        await CreateVerifiedUserAsync(_factory, postgres, "ana@exemplo.com");
        using var browser = await _factory.CreateBrowserAsync(Ct);

        var existing = await browser.PostJsonAsync("/api/v1/auth/password/forgot", new { email = "ana@exemplo.com" });
        var unknown = await browser.PostJsonAsync("/api/v1/auth/password/forgot", new { email = "ninguem@exemplo.com" });

        existing.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        unknown.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        (await unknown.Content.ReadAsStringAsync(Ct)).ShouldBe(await existing.Content.ReadAsStringAsync(Ct));
        (await EmailBodiesAsync(postgres, "ana@exemplo.com", "password-reset")).ShouldHaveSingleItem().ShouldContain("/reset-password#token=");
        (await EmailBodiesAsync(postgres, "ninguem@exemplo.com")).ShouldBeEmpty();
    }

    [Fact] // AUTH-004.AC-02, AC-09
    public async Task Reset_changes_password_revokes_all_sessions_emails_and_audits()
    {
        await CreateVerifiedUserAsync(_factory, postgres, "bia@exemplo.com");
        using var sessionA = await _factory.CreateBrowserAsync(Ct);
        using var sessionB = await _factory.CreateBrowserAsync(Ct);
        await sessionA.LoginAsync("bia@exemplo.com");
        await sessionB.LoginAsync("bia@exemplo.com");
        using var browser = await _factory.CreateBrowserAsync(Ct);
        await browser.PostJsonAsync("/api/v1/auth/password/forgot", new { email = "bia@exemplo.com" });
        var token = await LatestTokenAsync(postgres, "bia@exemplo.com", "password-reset");

        var response = await browser.PostJsonAsync("/api/v1/auth/password/reset", new { token, newPassword = OtherStrongPassword });

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await browser.LoginAsync("bia@exemplo.com", StrongPassword)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await ScalarAsync<long>(postgres, "SELECT count(*) FROM identity.sessions WHERE revoke_reason = 'password_reset'")).ShouldBe(2);
        (await sessionA.Http.GetAsync(new Uri("/api/v1/auth/me", UriKind.Relative), Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await browser.LoginAsync("bia@exemplo.com", OtherStrongPassword)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await EmailBodiesAsync(postgres, "bia@exemplo.com", "password-changed")).ShouldHaveSingleItem();
        (await ScalarAsync<string>(postgres, "SELECT metadata::text FROM audit.audit_events WHERE action = 'user.password_reset'"))
            .ShouldBe("{\"sessionsRevoked\": 2}");
    }

    [Fact] // AUTH-004.AC-03
    public async Task Reset_token_older_than_30_minutes_is_invalid()
    {
        await CreateVerifiedUserAsync(_factory, postgres, "caio@exemplo.com");
        using var browser = await _factory.CreateBrowserAsync(Ct);
        await browser.PostJsonAsync("/api/v1/auth/password/forgot", new { email = "caio@exemplo.com" });
        var token = await LatestTokenAsync(postgres, "caio@exemplo.com", "password-reset");
        _factory.Clock.Advance(TimeSpan.FromMinutes(30) + TimeSpan.FromSeconds(1));

        var response = await browser.PostJsonAsync("/api/v1/auth/password/reset", new { token, newPassword = OtherStrongPassword });

        (await response.CodeAsync()).ShouldBe("auth.token_invalid");
    }

    [Fact] // AUTH-004.AC-04, AC-05
    public async Task Only_the_latest_reset_token_works_and_only_once()
    {
        await CreateVerifiedUserAsync(_factory, postgres, "dora@exemplo.com");
        using var browser = await _factory.CreateBrowserAsync(Ct);
        await browser.PostJsonAsync("/api/v1/auth/password/forgot", new { email = "dora@exemplo.com" });
        var first = await LatestTokenAsync(postgres, "dora@exemplo.com", "password-reset");
        _factory.Clock.Advance(TimeSpan.FromSeconds(5));
        await browser.PostJsonAsync("/api/v1/auth/password/forgot", new { email = "dora@exemplo.com" });
        var second = await LatestTokenAsync(postgres, "dora@exemplo.com", "password-reset");

        (await (await browser.PostJsonAsync("/api/v1/auth/password/reset", new { token = first, newPassword = OtherStrongPassword })).CodeAsync())
            .ShouldBe("auth.token_invalid");
        (await browser.PostJsonAsync("/api/v1/auth/password/reset", new { token = second, newPassword = OtherStrongPassword }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await (await browser.PostJsonAsync("/api/v1/auth/password/reset", new { token = second, newPassword = "mais uma senha longa 7" })).CodeAsync())
            .ShouldBe("auth.token_invalid");
    }

    [Fact] // AUTH-004.AC-06, FR-07
    public async Task Reset_on_a_pending_account_verifies_the_email()
    {
        using var browser = await _factory.CreateBrowserAsync(Ct);
        await browser.SignupAsync("eva@exemplo.com");
        await browser.PostJsonAsync("/api/v1/auth/password/forgot", new { email = "eva@exemplo.com" });
        var token = await LatestTokenAsync(postgres, "eva@exemplo.com", "password-reset");

        (await browser.PostJsonAsync("/api/v1/auth/password/reset", new { token, newPassword = OtherStrongPassword }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await ScalarAsync<string>(postgres, "SELECT status || ':' || email_verified FROM identity.users")).ShouldBe("Active:true");
        (await ScalarAsync<string>(postgres, "SELECT metadata->>'via' FROM audit.audit_events WHERE action = 'user.email_verified'"))
            .ShouldBe("password_reset");
    }

    [Fact] // AUTH-004.FR-11 and policy on reset
    public async Task Reset_rejects_policy_violations_and_the_current_password_without_consuming_the_token()
    {
        await CreateVerifiedUserAsync(_factory, postgres, "fabio@exemplo.com");
        using var browser = await _factory.CreateBrowserAsync(Ct);
        await browser.PostJsonAsync("/api/v1/auth/password/forgot", new { email = "fabio@exemplo.com" });
        var token = await LatestTokenAsync(postgres, "fabio@exemplo.com", "password-reset");

        var weak = await browser.PostJsonAsync("/api/v1/auth/password/reset", new { token, newPassword = "curta" });
        var same = await browser.PostJsonAsync("/api/v1/auth/password/reset", new { token, newPassword = StrongPassword });

        (await weak.CodeAsync()).ShouldBe("auth.password_policy");
        (await same.CodeAsync()).ShouldBe("auth.password_policy");
        (await browser.PostJsonAsync("/api/v1/auth/password/reset", new { token, newPassword = OtherStrongPassword }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact] // AUTH-004.AC-07, AC-09
    public async Task Change_keeps_the_current_session_with_new_tokens_and_revokes_the_others()
    {
        await CreateVerifiedUserAsync(_factory, postgres, "gil@exemplo.com");
        using var current = await _factory.CreateBrowserAsync(Ct);
        using var other = await _factory.CreateBrowserAsync(Ct);
        await current.LoginAsync("gil@exemplo.com");
        await other.LoginAsync("gil@exemplo.com");
        var oldRefresh = current.Cookie("__Secure-nx_rt", "/api/v1/auth");
        var oldAccess = current.Cookie("__Host-nx_at");

        var response = await current.PostJsonAsync("/api/v1/auth/password/change",
            new { currentPassword = StrongPassword, newPassword = OtherStrongPassword });

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        current.Cookie("__Host-nx_at").ShouldNotBe(oldAccess);
        current.Cookie("__Secure-nx_rt", "/api/v1/auth").ShouldNotBe(oldRefresh);
        (await current.Http.GetAsync(new Uri("/api/v1/auth/me", UriKind.Relative), Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await other.Http.GetAsync(new Uri("/api/v1/auth/me", UriKind.Relative), Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await ScalarAsync<long>(postgres, "SELECT count(*) FROM identity.sessions WHERE revoke_reason = 'password_changed'")).ShouldBe(1);
        (await ScalarAsync<long>(postgres, "SELECT count(*) FROM identity.refresh_tokens WHERE used_at IS NOT NULL AND replaced_by_id IS NOT NULL")).ShouldBe(1);
        (await EmailBodiesAsync(postgres, "gil@exemplo.com", "password-changed")).ShouldHaveSingleItem();
        (await ScalarAsync<string>(postgres, "SELECT metadata::text FROM audit.audit_events WHERE action = 'user.password_changed'"))
            .ShouldBe("{\"sessionsRevoked\": 1}");
    }

    [Fact] // AUTH-004.AC-08
    public async Task Change_with_wrong_current_password_fails_and_counts_towards_lockout()
    {
        await CreateVerifiedUserAsync(_factory, postgres, "hugo@exemplo.com");
        using var browser = await _factory.CreateBrowserAsync(Ct);
        await browser.LoginAsync("hugo@exemplo.com");

        var response = await browser.PostJsonAsync("/api/v1/auth/password/change",
            new { currentPassword = "nao e a senha atual", newPassword = OtherStrongPassword });

        (await response.CodeAsync()).ShouldBe("auth.current_password_invalid");
        (await ScalarAsync<int>(postgres, "SELECT failed_login_count FROM identity.users")).ShouldBe(1);
    }

    [Fact] // AUTH-004 §8
    public async Task Change_requires_authentication()
    {
        using var browser = await _factory.CreateBrowserAsync(Ct);

        var response = await browser.PostJsonAsync("/api/v1/auth/password/change",
            new { currentPassword = StrongPassword, newPassword = OtherStrongPassword });

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
