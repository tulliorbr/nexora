using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Nexora.TestKit;
using static Nexora.IntegrationTests.Identity.IdentityTestHelpers;

namespace Nexora.IntegrationTests.Identity;

/// <summary>AUTH-001 (sign-up), with CSRF (AUTH README §2.4) and audit (AUD-001).</summary>
public sealed class SignupTests(PostgresFixture postgres) : IAsyncLifetime
{
    private readonly TestApiFactory _factory = new(postgres);

    public async ValueTask InitializeAsync() => await postgres.ResetAsync();

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    [Fact] // AUTH-001.AC-01, AC-11, AUD-001.AC-09
    public async Task New_email_creates_pending_user_with_hashed_password_and_verification_email()
    {
        using var browser = await _factory.CreateBrowserAsync(Ct);

        var response = await browser.SignupAsync("ana@exemplo.com");

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("status").GetString().ShouldBe("accepted");
        (await ScalarAsync<string>(postgres, "SELECT status FROM identity.users WHERE email_normalized = 'ana@exemplo.com'")).ShouldBe("PendingVerification");
        var hash = await ScalarAsync<string>(postgres, "SELECT password_hash FROM identity.users");
        hash.ShouldNotBeNull().ShouldNotContain(StrongPassword);
        (await EmailBodiesAsync(postgres, "ana@exemplo.com", "verify-email")).ShouldHaveSingleItem().ShouldContain("/verify-email#token=");
        response.SetCookieHeaders().ShouldNotContain(c => c.StartsWith("__Host-nx_at", StringComparison.Ordinal) || c.StartsWith("__Secure-nx_rt", StringComparison.Ordinal));
        (await ScalarAsync<long>(postgres,
            "SELECT count(*) FROM audit.audit_events WHERE action = 'user.signed_up' AND scope = 'user' AND organization_id IS NULL AND subject_user_id IS NOT NULL AND metadata->>'method' = 'password'"))
            .ShouldBe(1);
    }

    [Fact] // AUTH-001.AC-02, AC-06 (uniform body)
    public async Task Active_email_gets_identical_response_no_change_and_informative_email()
    {
        await CreateVerifiedUserAsync(_factory, postgres, "bia@exemplo.com");
        var before = await ScalarAsync<string>(postgres, "SELECT password_hash || display_name || security_stamp FROM identity.users");
        using var browser = await _factory.CreateBrowserAsync(Ct);

        var newEmail = await browser.SignupAsync("novo@exemplo.com");
        var existing = await browser.SignupAsync("BIA@exemplo.com", OtherStrongPassword, "Outra Pessoa");

        existing.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        (await existing.Content.ReadAsStringAsync(Ct)).ShouldBe(await newEmail.Content.ReadAsStringAsync(Ct));
        (await ScalarAsync<string>(postgres, "SELECT password_hash || display_name || security_stamp FROM identity.users WHERE email_normalized = 'bia@exemplo.com'"))
            .ShouldBe(before);
        (await EmailBodiesAsync(postgres, "bia@exemplo.com", "signup-attempt")).ShouldHaveSingleItem();
        (await AuditCountAsync(postgres, "user.signed_up", "bia@exemplo.com")).ShouldBe(1);
    }

    [Fact] // AUTH-001.AC-03
    public async Task Pending_email_replaces_data_and_invalidates_previous_verification_token()
    {
        using var browser = await _factory.CreateBrowserAsync(Ct);
        await browser.SignupAsync("caio@exemplo.com");
        var firstToken = await LatestTokenAsync(postgres, "caio@exemplo.com", "verify-email");
        _factory.Clock.Advance(TimeSpan.FromSeconds(5));

        (await browser.SignupAsync("caio@exemplo.com", OtherStrongPassword, "Caio Novo")).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        var secondToken = await LatestTokenAsync(postgres, "caio@exemplo.com", "verify-email");

        secondToken.ShouldNotBe(firstToken);
        (await browser.PostJsonAsync("/api/v1/auth/email/verify", new { token = firstToken })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await browser.PostJsonAsync("/api/v1/auth/email/verify", new { token = secondToken })).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await browser.LoginAsync("caio@exemplo.com", StrongPassword)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await browser.LoginAsync("caio@exemplo.com", OtherStrongPassword)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ScalarAsync<string>(postgres, "SELECT display_name FROM identity.users")).ShouldBe("Caio Novo");
    }

    [Theory] // AUTH-001.AC-04
    [InlineData("curta1234", "A senha deve ter pelo menos 10 caracteres.")]
    [InlineData("password123", "Esta senha é muito comum. Escolha outra.")]
    [InlineData("xx-dora@exemplo.com-xx", "A senha não pode conter o seu e-mail.")]
    public async Task Password_outside_policy_is_rejected_with_reason(string password, string reason)
    {
        using var browser = await _factory.CreateBrowserAsync(Ct);

        var response = await browser.SignupAsync("dora@exemplo.com", password);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await response.ProblemAsync();
        problem.GetProperty("code").GetString().ShouldBe("auth.password_policy");
        problem.GetProperty("errors").GetProperty("password").EnumerateArray().Select(e => e.GetString()).ShouldContain(reason);
        (await ScalarAsync<long>(postgres, "SELECT count(*) FROM identity.users")).ShouldBe(0);
    }

    [Fact] // AUTH-001.AC-05
    public async Task Ten_lowercase_letters_without_composition_rules_are_accepted()
    {
        using var browser = await _factory.CreateBrowserAsync(Ct);

        (await browser.SignupAsync("eva@exemplo.com", "zqxwvutsrp")).StatusCode.ShouldBe(HttpStatusCode.Accepted);
    }

    [Fact] // AUTH-001.AC-06
    public async Task Missing_terms_acceptance_is_a_validation_error_on_acceptTerms()
    {
        using var browser = await _factory.CreateBrowserAsync(Ct);

        var response = await browser.PostJsonAsync("/api/v1/auth/signup",
            new { displayName = "Fabio", email = "fabio@exemplo.com", password = StrongPassword, acceptTerms = false, termsVersion = "2026-12" });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await response.ProblemAsync();
        problem.GetProperty("code").GetString().ShouldBe("validation.failed");
        problem.GetProperty("errors").TryGetProperty("acceptTerms", out _).ShouldBeTrue();
    }

    [Fact] // AUTH-001 §10: outdated terms version
    public async Task Outdated_terms_version_is_rejected()
    {
        using var browser = await _factory.CreateBrowserAsync(Ct);

        var response = await browser.PostJsonAsync("/api/v1/auth/signup",
            new { displayName = "Gil", email = "gil@exemplo.com", password = StrongPassword, acceptTerms = true, termsVersion = "2020-01" });

        (await response.ProblemAsync()).GetProperty("errors").TryGetProperty("termsVersion", out _).ShouldBeTrue();
    }

    [Fact] // AUTH-001.AC-07
    public async Task Twenty_parallel_signups_of_the_same_new_email_create_exactly_one_user()
    {
        var browsers = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => _factory.CreateBrowserAsync(Ct)));

        var responses = await Task.WhenAll(browsers.Select(b => b.SignupAsync("hugo@exemplo.com")));

        responses.ShouldAllBe(r => r.StatusCode == HttpStatusCode.Accepted);
        (await ScalarAsync<long>(postgres, "SELECT count(*) FROM identity.users WHERE email_normalized = 'hugo@exemplo.com'")).ShouldBe(1);
        foreach (var browser in browsers)
        {
            browser.Dispose();
        }
    }

    [Fact] // AUTH README §2.4, NFR-SEC-04
    public async Task Signup_without_antiforgery_header_is_rejected_before_touching_the_database()
    {
        using var browser = await _factory.CreateBrowserAsync(Ct);
        browser.SendCsrfHeader = false;

        var response = await browser.SignupAsync("ivo@exemplo.com");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.CodeAsync()).ShouldBe("csrf.invalid");
        (await ScalarAsync<long>(postgres, "SELECT count(*) FROM identity.users")).ShouldBe(0);
    }

    [Fact] // AUTH-001.AC-09 — statistical check, tolerant by design (spec §14); never skipped silently.
    [Trait("Category", "Statistical")]
    public async Task Response_time_does_not_reveal_whether_the_email_exists()
    {
        await CreateVerifiedUserAsync(_factory, postgres, "existe@exemplo.com");
        using var browser = await _factory.CreateBrowserAsync(Ct);
        // Warm-up: JIT, connection pool and PBKDF2 code paths, so the first samples do not skew either series.
        for (var i = 0; i < 5; i++)
        {
            await TimeAsync(() => browser.SignupAsync($"aquecimento{i}@exemplo.com"));
            await TimeAsync(() => browser.SignupAsync("existe@exemplo.com"));
        }

        var newTimes = new List<double>();
        var existingTimes = new List<double>();
        for (var i = 0; i < 40; i++)
        {
            // Interleaved, alternating which branch runs first, so machine-wide slowdowns hit both series alike.
            if (i % 2 == 0)
            {
                newTimes.Add(await TimeAsync(() => browser.SignupAsync($"novo{i}@exemplo.com")));
                existingTimes.Add(await TimeAsync(() => browser.SignupAsync("existe@exemplo.com")));
            }
            else
            {
                existingTimes.Add(await TimeAsync(() => browser.SignupAsync("existe@exemplo.com")));
                newTimes.Add(await TimeAsync(() => browser.SignupAsync($"novo{i}@exemplo.com")));
            }
        }

        // A real leak (skipping the password hash for existing e-mails) differs by the full PBKDF2 cost; the tolerance
        // scales with the machine's speed so slow CI runners do not fail on noise, and never drops below 50 ms.
        var newMedian = Median(newTimes);
        var existingMedian = Median(existingTimes);
        var tolerance = Math.Max(50, 0.25 * Math.Max(newMedian, existingMedian));
        Math.Abs(newMedian - existingMedian).ShouldBeLessThan(
            tolerance, $"median new={newMedian:F1} ms, existing={existingMedian:F1} ms");
    }

    private static async Task<double> TimeAsync(Func<Task<HttpResponseMessage>> action)
    {
        var start = System.Diagnostics.Stopwatch.GetTimestamp();
        using var response = await action();
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        return System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    }

    private static double Median(List<double> values)
    {
        var sorted = values.Order().ToList();
        return sorted[sorted.Count / 2];
    }
}
