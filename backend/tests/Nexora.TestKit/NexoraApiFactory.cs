using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Nexora.TestKit;

/// <summary>Hosts the real API against the <see cref="PostgresFixture"/> database. Background outbox polling is off;
/// tests drive processing explicitly for determinism (NFR-ENV-04).</summary>
public class NexoraApiFactory(PostgresFixture postgres) : WebApplicationFactory<Program>
{
    private static readonly string EphemeralSigningKey = CreateSigningKey();

    public FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));

    /// <summary>Per-factory configuration (e.g. relaxed rate limits). Rate limits are never disabled in code
    /// (AUTH-007 §12): tests that do not exercise them raise the limits explicitly here.</summary>
    public Dictionary<string, string?> ConfigurationOverrides { get; } = RelaxedRateLimits();

    /// <summary>A browser-like client (HTTPS, cookie jar, antiforgery header) with the CSRF pair already issued.</summary>
    public async Task<BrowserSession> CreateBrowserAsync(CancellationToken cancellationToken = default)
    {
        var browser = new BrowserSession(this);
        await browser.InitializeCsrfAsync(cancellationToken);
        return browser;
    }

    public static Dictionary<string, string?> RelaxedRateLimits()
    {
        string[] policies = ["auth-login-ip", "auth-login-account", "auth-signup", "auth-email-target", "auth-email-ip", "auth-token-ip", "auth-refresh", "api-authenticated"];
        var values = new Dictionary<string, string?>();
        foreach (var policy in policies)
        {
            values[$"RateLimiting:Policies:{policy}:PermitLimit"] = "100000";
            values[$"RateLimiting:Policies:{policy}:WindowSeconds"] = "60";
        }

        return values;
    }

    private static string CreateSigningKey()
    {
        using var key = System.Security.Cryptography.ECDsa.Create(System.Security.Cryptography.ECCurve.NamedCurves.nistP256);
        return key.ExportPkcs8PrivateKeyPem();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.UseEnvironment("Test");
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:App"] = postgres.AppConnectionString,
            ["ConnectionStrings:System"] = postgres.SystemConnectionString,
            ["Outbox:Enabled"] = "false",
            ["Identity:Cleanup:Enabled"] = "false",
            ["Telemetry:OtlpEndpoint"] = "",
            ["Email:Smtp:Host"] = "smtp.invalid",
            ["Authentication:Jwt:SigningKeys:0:Kid"] = "test-key",
            ["Authentication:Jwt:SigningKeys:0:PrivateKeyPem"] = EphemeralSigningKey,
            ["Authentication:Session:RevocationCacheSeconds"] = "0",
            // Test-only: fast hashing (validated to be allowed only in the Test environment).
            ["Identity:Password:Iterations"] = "1000",
        }));
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(ConfigurationOverrides));
        builder.ConfigureServices(services =>
        {
            services.AddSingleton<TimeProvider>(Clock);
            ConfigureTestServices(services);
        });
    }

    /// <summary>Hook for test-specific service replacements.</summary>
    protected virtual void ConfigureTestServices(IServiceCollection services)
    {
    }
}
