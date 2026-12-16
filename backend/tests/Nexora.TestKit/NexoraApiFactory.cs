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
    public FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.UseEnvironment("Test");
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:App"] = postgres.AppConnectionString,
            ["ConnectionStrings:System"] = postgres.SystemConnectionString,
            ["Outbox:Enabled"] = "false",
            ["Telemetry:OtlpEndpoint"] = "",
            ["Email:Smtp:Host"] = "smtp.invalid",
        }));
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
