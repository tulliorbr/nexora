using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Nexora.TestKit;
using static Nexora.IntegrationTests.Identity.IdentityTestHelpers;

namespace Nexora.IntegrationTests.Identity;

/// <summary>AUTH-003 (login, logout, me) and access token validation (AUTH-006.AC-01/AC-08/AC-09).</summary>
public sealed class LoginTests(PostgresFixture postgres) : IAsyncLifetime
{
    private readonly TestApiFactory _factory = new(postgres);

    public async ValueTask InitializeAsync() => await postgres.ResetAsync();

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    [Fact] // AUTH-003.AC-01
    public async Task Successful_login_sets_secure_session_cookies_and_creates_an_active_session()
    {
        await CreateVerifiedUserAsync(_factory, postgres, "ana@exemplo.com");
        using var browser = await _factory.CreateBrowserAsync(Ct);

        var response = await browser.LoginAsync("ana@exemplo.com");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        body.GetProperty("user").GetProperty("email").GetString().ShouldBe("ana@exemplo.com");
        body.GetProperty("organizations").GetArrayLength().ShouldBe(0);
        var cookies = response.SetCookieHeaders().ToList();
        var access = cookies.Single(c => c.StartsWith("__Host-nx_at=", StringComparison.Ordinal)).ToLowerInvariant();
        access.ShouldContain("httponly");
        access.ShouldContain("secure");
        access.ShouldContain("samesite=strict");
        access.ShouldContain("path=/;");
        var refresh = cookies.Single(c => c.StartsWith("__Secure-nx_rt=", StringComparison.Ordinal)).ToLowerInvariant();
        refresh.ShouldContain("httponly");
        refresh.ShouldContain("secure");
        refresh.ShouldContain("samesite=strict");
        refresh.ShouldContain("path=/api/v1/auth");
        (await ScalarAsync<long>(postgres, "SELECT count(*) FROM identity.sessions WHERE revoked_at IS NULL")).ShouldBe(1);
        (await ScalarAsync<long>(postgres, "SELECT count(*) FROM identity.refresh_tokens WHERE used_at IS NULL")).ShouldBe(1);
        (await AuditCountAsync(postgres, "user.logged_in", "ana@exemplo.com")).ShouldBe(1);

        var me = await browser.Http.GetFromJsonAsync<JsonElement>("/api/v1/auth/me", Ct);
        me.GetProperty("displayName").GetString().ShouldBe("Ana Souza");
        me.GetProperty("loginMethods").EnumerateArray().Select(m => m.GetString()).ShouldBe(["password"]);
    }

    [Fact] // AUTH-003.AC-02
    public async Task Unknown_email_wrong_password_and_locked_account_get_identical_responses()
    {
        await CreateVerifiedUserAsync(_factory, postgres, "bia@exemplo.com");
        await CreateVerifiedUserAsync(_factory, postgres, "bloq@exemplo.com");
        await ExecuteAsync(postgres, "UPDATE identity.users SET lockout_end = $1 WHERE email_normalized = 'bloq@exemplo.com'", _factory.Clock.GetUtcNow().AddHours(1));
        using var browser = await _factory.CreateBrowserAsync(Ct);

        var unknown = await browser.LoginAsync("ninguem@exemplo.com");
        var wrong = await browser.LoginAsync("bia@exemplo.com", "senha errada mas longa");
        var locked = await browser.LoginAsync("bloq@exemplo.com"); // correct password while locked

        foreach (var response in new[] { unknown, wrong, locked })
        {
            response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        var bodies = await Task.WhenAll(new[] { unknown, wrong, locked }.Select(WithoutTraceIdAsync));
        bodies.Distinct().ShouldHaveSingleItem();
        bodies[0].ShouldContain("auth.invalid_credentials");
    }

    [Fact] // AUTH-003.AC-03
    public async Task Pending_account_with_correct_password_gets_email_not_verified_and_no_session()
    {
        using var browser = await _factory.CreateBrowserAsync(Ct);
        await browser.SignupAsync("caio@exemplo.com");

        var correct = await browser.LoginAsync("caio@exemplo.com");
        var wrong = await browser.LoginAsync("caio@exemplo.com", "senha errada mas longa");

        correct.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await correct.CodeAsync()).ShouldBe("auth.email_not_verified");
        correct.SetCookieHeaders().ShouldNotContain(c => c.StartsWith("__Host-nx_at", StringComparison.Ordinal));
        (await wrong.CodeAsync()).ShouldBe("auth.invalid_credentials");
        (await ScalarAsync<long>(postgres, "SELECT count(*) FROM identity.sessions")).ShouldBe(0);
    }

    [Fact] // AUTH-003.AC-04
    public async Task Login_without_antiforgery_header_is_rejected()
    {
        await CreateVerifiedUserAsync(_factory, postgres, "dora@exemplo.com");
        using var browser = await _factory.CreateBrowserAsync(Ct);
        browser.SendCsrfHeader = false;

        var response = await browser.LoginAsync("dora@exemplo.com");

        (await response.CodeAsync()).ShouldBe("csrf.invalid");
        (await ScalarAsync<long>(postgres, "SELECT count(*) FROM identity.sessions")).ShouldBe(0);
    }

    [Fact] // AUTH-003.AC-05, AUTH-006.AC-09 (cache disabled in tests)
    public async Task Logout_revokes_the_session_clears_cookies_and_rejects_the_old_access_token()
    {
        await CreateVerifiedUserAsync(_factory, postgres, "eva@exemplo.com");
        using var browser = await _factory.CreateBrowserAsync(Ct);
        await browser.LoginAsync("eva@exemplo.com");
        var oldAccessToken = browser.Cookie("__Host-nx_at")!;

        var response = await browser.PostJsonAsync("/api/v1/auth/logout");

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        response.SetCookieHeaders().ShouldContain(c => c.StartsWith("__Host-nx_at=;", StringComparison.Ordinal) && c.Contains("expires=Thu, 01 Jan 1970", StringComparison.OrdinalIgnoreCase));
        (await ScalarAsync<string>(postgres, "SELECT revoke_reason FROM identity.sessions")).ShouldBe("logout");
        (await AuditCountAsync(postgres, "user.logged_out", "eva@exemplo.com")).ShouldBe(1);

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/auth/me");
        using var attacker = _factory.CreateClient(new() { BaseAddress = BrowserSession.Origin, HandleCookies = false });
        request.Headers.Add("Cookie", $"__Host-nx_at={oldAccessToken}");
        var replay = await attacker.SendAsync(request, Ct);
        replay.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await replay.CodeAsync()).ShouldBe("auth.session_invalid");
    }

    [Fact] // AUTH-003.AC-06
    public async Task Logout_is_idempotent_even_without_cookies()
    {
        using var browser = await _factory.CreateBrowserAsync(Ct);

        (await browser.PostJsonAsync("/api/v1/auth/logout")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await browser.PostJsonAsync("/api/v1/auth/logout")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact] // AUTH-003.FR-09: logout with an expired access token uses the refresh cookie
    public async Task Logout_after_access_token_expiry_still_revokes_the_session()
    {
        await CreateVerifiedUserAsync(_factory, postgres, "fabio@exemplo.com");
        using var browser = await _factory.CreateBrowserAsync(Ct);
        await browser.LoginAsync("fabio@exemplo.com");
        _factory.Clock.Advance(TimeSpan.FromMinutes(11));

        (await browser.PostJsonAsync("/api/v1/auth/logout")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await ScalarAsync<string>(postgres, "SELECT revoke_reason FROM identity.sessions")).ShouldBe("logout");
    }

    [Fact] // AUTH-006.AC-01 (first half) / AUTH-003 §8
    public async Task Expired_access_token_returns_token_expired_and_missing_one_returns_unauthenticated()
    {
        await CreateVerifiedUserAsync(_factory, postgres, "gil@exemplo.com");
        using var browser = await _factory.CreateBrowserAsync(Ct);
        await browser.LoginAsync("gil@exemplo.com");
        _factory.Clock.Advance(TimeSpan.FromMinutes(11));

        var expired = await browser.Http.GetAsync(new Uri("/api/v1/auth/me", UriKind.Relative), Ct);
        using var anonymous = await _factory.CreateBrowserAsync(Ct);
        var missing = await anonymous.Http.GetAsync(new Uri("/api/v1/auth/me", UriKind.Relative), Ct);

        (await expired.CodeAsync()).ShouldBe("auth.token_expired");
        (await missing.CodeAsync()).ShouldBe("auth.unauthenticated");
    }

    [Theory] // AUTH-006.AC-08
    [InlineData("tampered")]
    [InlineData("alg-none")]
    [InlineData("unknown-kid")]
    public async Task Forged_access_tokens_are_rejected(string kind)
    {
        await CreateVerifiedUserAsync(_factory, postgres, "hugo@exemplo.com");
        using var browser = await _factory.CreateBrowserAsync(Ct);
        await browser.LoginAsync("hugo@exemplo.com");
        var parts = browser.Cookie("__Host-nx_at")!.Split('.');
        var forged = kind switch
        {
            "tampered" => $"{parts[0]}.{Encode(Decode(parts[1]).Replace("\"sub\":\"", "\"sub\":\"0", StringComparison.Ordinal))}.{parts[2]}",
            "alg-none" => $"{Encode("{\"alg\":\"none\",\"typ\":\"JWT\"}")}.{parts[1]}.",
            _ => $"{Encode(Decode(parts[0]).Replace("test-key", "other-key", StringComparison.Ordinal))}.{parts[1]}.{parts[2]}",
        };

        using var client = _factory.CreateClient(new() { BaseAddress = BrowserSession.Origin, HandleCookies = false });
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/auth/me");
        request.Headers.Add("Cookie", $"__Host-nx_at={forged}");
        var response = await client.SendAsync(request, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await response.CodeAsync()).ShouldBe("auth.unauthenticated");
    }

    [Fact] // AUTH-003.AC-10, FR-06
    public async Task Login_rehashes_passwords_stored_with_fewer_iterations()
    {
        await CreateVerifiedUserAsync(_factory, postgres, "ivo@exemplo.com");
        var weak = new Microsoft.AspNetCore.Identity.PasswordHasher<object>(Microsoft.Extensions.Options.Options.Create(
            new Microsoft.AspNetCore.Identity.PasswordHasherOptions { IterationCount = 500 })).HashPassword(new object(), StrongPassword);
        await ExecuteAsync(postgres, "UPDATE identity.users SET password_hash = $1", weak);
        using var browser = await _factory.CreateBrowserAsync(Ct);

        (await browser.LoginAsync("ivo@exemplo.com")).StatusCode.ShouldBe(HttpStatusCode.OK);

        var stored = await ScalarAsync<string>(postgres, "SELECT password_hash FROM identity.users");
        stored.ShouldNotBe(weak);
        IterationsOf(stored!).ShouldBe(1000);
    }

    [Fact] // AUTH-006.AC-07
    public async Task Twenty_first_session_evicts_the_least_recently_used_one()
    {
        await CreateVerifiedUserAsync(_factory, postgres, "julia@exemplo.com");
        for (var i = 0; i < 21; i++)
        {
            using var browser = await _factory.CreateBrowserAsync(Ct);
            (await browser.LoginAsync("julia@exemplo.com")).StatusCode.ShouldBe(HttpStatusCode.OK);
            _factory.Clock.Advance(TimeSpan.FromSeconds(1));
        }

        (await ScalarAsync<long>(postgres, "SELECT count(*) FROM identity.sessions WHERE revoked_at IS NULL")).ShouldBe(20);
        (await ScalarAsync<string>(postgres, "SELECT revoke_reason FROM identity.sessions ORDER BY created_at LIMIT 1")).ShouldBe("session_limit");
    }

    private static async Task<string> WithoutTraceIdAsync(HttpResponseMessage response)
    {
        var json = await response.ProblemAsync();
        var copy = json.EnumerateObject().Where(p => p.Name != "traceId").ToDictionary(p => p.Name, p => p.Value.ToString());
        return JsonSerializer.Serialize(copy);
    }

    private static int IterationsOf(string hash)
    {
        var bytes = Convert.FromBase64String(hash);
        return (bytes[5] << 24) | (bytes[6] << 16) | (bytes[7] << 8) | bytes[8];
    }

    private static string Decode(string segment) =>
        Encoding.UTF8.GetString(System.Buffers.Text.Base64Url.DecodeFromChars(segment));

    private static string Encode(string json) =>
        System.Buffers.Text.Base64Url.EncodeToString(Encoding.UTF8.GetBytes(json));
}
