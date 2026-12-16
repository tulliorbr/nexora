using System.Diagnostics.Metrics;
using System.Net;
using Nexora.TestKit;
using static Nexora.IntegrationTests.Identity.IdentityTestHelpers;

namespace Nexora.IntegrationTests.Identity;

/// <summary>AUTH-007 (rate limits with production values, lockout, forwarded headers, metrics, log hygiene).</summary>
public sealed class AbuseProtectionTests(PostgresFixture postgres) : IAsyncLifetime
{
    private readonly TestApiFactory _factory = CreateFactory(postgres);

    public async ValueTask InitializeAsync() => await postgres.ResetAsync();

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    [Fact] // AUTH-007.AC-01
    public async Task Sixth_login_in_a_minute_for_the_same_ip_and_email_is_rate_limited()
    {
        using var browser = await _factory.CreateBrowserAsync(Ct);
        for (var i = 0; i < 5; i++)
        {
            (await browser.LoginAsync("alvo@exemplo.com", "tentativa errada longa")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        var limited = await browser.LoginAsync("alvo@exemplo.com", "tentativa errada longa");

        limited.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        (await limited.CodeAsync()).ShouldBe("rate_limited");
        limited.Headers.RetryAfter.ShouldNotBeNull();

        _factory.Clock.Advance(TimeSpan.FromSeconds(61));
        (await browser.LoginAsync("alvo@exemplo.com", "tentativa errada longa")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact] // AUTH-007.AC-02, AC-07 (X-Forwarded-For from an untrusted peer is ignored)
    public async Task Twenty_first_login_from_one_ip_is_limited_even_with_spoofed_forwarded_headers()
    {
        using var browser = await _factory.CreateBrowserAsync(Ct);
        for (var i = 0; i < 20; i++)
        {
            browser.Http.DefaultRequestHeaders.Remove("X-Forwarded-For");
            browser.Http.DefaultRequestHeaders.Add("X-Forwarded-For", $"203.0.113.{i}");
            (await browser.LoginAsync($"conta{i}@exemplo.com", "tentativa errada longa")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        var limited = await browser.LoginAsync("conta21@exemplo.com", "tentativa errada longa");

        limited.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Fact] // AUTH-007.AC-03, AC-05
    public async Task Ten_failures_lock_the_account_for_15_minutes_and_notify_the_owner_once()
    {
        await CreateVerifiedUserAsync(_factory, postgres, "lock@exemplo.com");
        using var browser = await _factory.CreateBrowserAsync(Ct);

        await FailLoginsAsync(browser, "lock@exemplo.com", 10);

        (await browser.LoginAsync("lock@exemplo.com")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized); // correct password, locked
        (await EmailBodiesAsync(postgres, "lock@exemplo.com", "account-locked")).ShouldHaveSingleItem();
        (await AuditCountAsync(postgres, "user.locked_out", "lock@exemplo.com")).ShouldBe(1);

        _factory.Clock.Advance(TimeSpan.FromMinutes(15) + TimeSpan.FromSeconds(1));
        (await browser.LoginAsync("lock@exemplo.com")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact] // AUTH-007.AC-04, AC-05
    public async Task Second_consecutive_lockout_lasts_30_minutes_without_a_second_email()
    {
        await CreateVerifiedUserAsync(_factory, postgres, "lock2@exemplo.com");
        using var browser = await _factory.CreateBrowserAsync(Ct);
        await FailLoginsAsync(browser, "lock2@exemplo.com", 10);
        _factory.Clock.Advance(TimeSpan.FromMinutes(15) + TimeSpan.FromSeconds(1));

        await FailLoginsAsync(browser, "lock2@exemplo.com", 10);

        var lockoutEnd = await ScalarAsync<DateTime>(postgres, "SELECT lockout_end FROM identity.users");
        // FailLoginsAsync advanced the clock 13 s after the locking attempt.
        (new DateTimeOffset(lockoutEnd, TimeSpan.Zero) - _factory.Clock.GetUtcNow().AddSeconds(-13)).ShouldBe(TimeSpan.FromMinutes(30), TimeSpan.FromSeconds(1));
        (await EmailBodiesAsync(postgres, "lock2@exemplo.com", "account-locked")).ShouldHaveSingleItem();
    }

    [Fact] // AUTH-007.AC-06
    public async Task Fourth_recovery_request_in_an_hour_is_accepted_but_not_sent()
    {
        await CreateVerifiedUserAsync(_factory, postgres, "rec@exemplo.com");
        var responses = new List<string>();
        for (var i = 0; i < 4; i++)
        {
            using var browser = await _factory.CreateBrowserAsync(Ct);
            var response = await browser.PostJsonAsync("/api/v1/auth/password/forgot", new { email = "rec@exemplo.com" });
            response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
            responses.Add(await response.Content.ReadAsStringAsync(Ct));
        }

        responses.Distinct().ShouldHaveSingleItem();
        (await EmailBodiesAsync(postgres, "rec@exemplo.com", "password-reset")).Count.ShouldBe(3);
    }

    [Fact] // AUTH-007.AC-08
    public async Task Metrics_reflect_attempts_lockouts_and_rate_limiting()
    {
        var measurements = new List<(string Name, long Value, string Tags)>();
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, l) =>
        {
            if (instrument.Meter.Name == "Nexora" && instrument.Name.StartsWith("nexora.auth.", StringComparison.Ordinal))
            {
                l.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<long>((instrument, value, tags, _) =>
        {
            lock (measurements)
            {
                measurements.Add((instrument.Name, value, string.Join(',', tags.ToArray().Select(t => $"{t.Key}={t.Value}"))));
            }
        });
        listener.Start();
        await CreateVerifiedUserAsync(_factory, postgres, "metric@exemplo.com");
        using var browser = await _factory.CreateBrowserAsync(Ct);

        await FailLoginsAsync(browser, "metric@exemplo.com", 10);
        for (var i = 0; i < 6; i++)
        {
            await browser.LoginAsync("outra@exemplo.com", "tentativa errada longa");
        }

        measurements.Count(m => m.Name == "nexora.auth.login.attempts" && m.Tags == "result=invalid_credentials").ShouldBeGreaterThanOrEqualTo(15);
        measurements.Count(m => m.Name == "nexora.auth.lockouts").ShouldBe(1);
        measurements.ShouldContain(m => m.Name == "nexora.auth.rate_limited" && m.Tags == "policy=auth-login-account");
    }

    private async Task FailLoginsAsync(BrowserSession browser, string email, int count)
    {
        for (var i = 0; i < count; i++)
        {
            (await browser.LoginAsync(email, "tentativa errada longa")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
            _factory.Clock.Advance(TimeSpan.FromSeconds(13)); // stay under auth-login-account (5/min)
        }
    }

    private static TestApiFactory CreateFactory(PostgresFixture postgres)
    {
        var factory = new TestApiFactory(postgres);
        // Production values for the policies under test (AUTH-007 §5); the rest stay relaxed explicitly.
        factory.ConfigurationOverrides["RateLimiting:Policies:auth-login-ip:PermitLimit"] = "20";
        factory.ConfigurationOverrides["RateLimiting:Policies:auth-login-account:PermitLimit"] = "5";
        factory.ConfigurationOverrides["RateLimiting:Policies:auth-email-target:PermitLimit"] = "3";
        factory.ConfigurationOverrides["RateLimiting:Policies:auth-email-target:WindowSeconds"] = "3600";
        return factory;
    }
}
