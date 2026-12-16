using System.Text.Json;
using System.Text.Json.Nodes;
using Nexora.TestKit;

namespace Nexora.IntegrationTests.Contracts;

/// <summary>
/// NFR-MNT-04 / ADR-010: contracts/openapi.json must match the document served by the API. Regenerate with
/// <c>UPDATE_CONTRACTS=1 dotnet test</c>; the frontend client is generated from that file.
/// </summary>
public sealed class OpenApiContractTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };
    private readonly TestApiFactory _factory = new(postgres);

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Committed_openapi_document_matches_the_api()
    {
        var served = await _factory.CreateClient().GetStringAsync(new Uri("/openapi/v1.json", UriKind.Relative), TestContext.Current.CancellationToken);
        var normalized = JsonNode.Parse(served)!.ToJsonString(Indented).ReplaceLineEndings("\n") + "\n";
        var path = RepositoryPaths.Combine("contracts", "openapi.json");

        if (Environment.GetEnvironmentVariable("UPDATE_CONTRACTS") == "1")
        {
            await File.WriteAllTextAsync(path, normalized, TestContext.Current.CancellationToken);
        }

        File.Exists(path).ShouldBeTrue("contracts/openapi.json is missing: run UPDATE_CONTRACTS=1 dotnet test");
        var committed = (await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken)).ReplaceLineEndings("\n");
        committed.ShouldBe(normalized, "API contract changed: run UPDATE_CONTRACTS=1 dotnet test and regenerate the frontend client");
    }
}
