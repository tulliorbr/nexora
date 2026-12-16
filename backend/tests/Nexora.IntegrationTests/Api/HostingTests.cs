using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Nexora.TestKit;

namespace Nexora.IntegrationTests.Api;

/// <summary>OBS-002 (health), API-000 (ProblemDetails), NFR-SEC-08 (security headers).</summary>
public sealed class HostingTests(PostgresFixture postgres) : IAsyncLifetime
{
    private readonly TestApiFactory _factory = new(postgres);

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Live_health_check_does_not_touch_dependencies()
    {
        var response = await _factory.CreateClient().GetAsync(new Uri("/health/live", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Ready_health_check_reports_database_and_migrations()
    {
        var body = await _factory.CreateClient().GetFromJsonAsync<JsonElement>("/health/ready", TestContext.Current.CancellationToken);

        body.GetProperty("status").GetString().ShouldBe("Healthy");
        body.GetProperty("checks").GetProperty("postgres").GetString().ShouldBe("Healthy");
        body.GetProperty("checks").GetProperty("migrations").GetString().ShouldBe("Healthy");
    }

    [Fact]
    public async Task Unknown_api_route_returns_problem_details_with_code_and_trace_id()
    {
        var response = await _factory.CreateClient().GetAsync(new Uri("/api/v1/does-not-exist", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        problem.GetProperty("code").GetString().ShouldBe("resource.not_found");
        problem.GetProperty("traceId").GetString().ShouldNotBeNullOrWhiteSpace();
    }

    [Theory]
    [InlineData("/health/live")]
    [InlineData("/api/v1/does-not-exist")]
    public async Task Responses_carry_security_headers(string path)
    {
        var response = await _factory.CreateClient().GetAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken);

        response.Headers.GetValues("X-Content-Type-Options").ShouldContain("nosniff");
        response.Headers.GetValues("Referrer-Policy").ShouldContain("strict-origin-when-cross-origin");
        response.Headers.GetValues("X-Frame-Options").ShouldContain("DENY");
        response.Headers.GetValues("Content-Security-Policy").Single().ShouldContain("frame-ancestors 'none'");
    }
}
