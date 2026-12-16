using Microsoft.Extensions.DependencyInjection;
using Nexora.BuildingBlocks.Persistence;
using Nexora.TestKit;
using Npgsql;
using static Nexora.IntegrationTests.Identity.IdentityTestHelpers;

namespace Nexora.IntegrationTests.Persistence;

/// <summary>Unit of work lifecycle against the real connection pool (specs/04-architecture §9, NFR-CON-01).</summary>
public sealed class UnitOfWorkTests(PostgresFixture postgres) : IAsyncLifetime
{
    private readonly TestApiFactory _factory = new(postgres);

    public async ValueTask InitializeAsync() => await postgres.ResetAsync();

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    [Fact] // Regression: a second dispose used to roll back the transaction of the next unit of work on the same pooled connector.
    public async Task Late_second_dispose_never_affects_the_next_unit_of_work_on_the_same_connector()
    {
        var firstScope = _factory.Services.CreateAsyncScope();
        var first = firstScope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        await first.SetUserAsync(Guid.CreateVersion7(), Ct);
        await ((IAsyncDisposable)first).DisposeAsync(); // connector goes back to the pool

        await using var secondScope = _factory.Services.CreateAsyncScope();
        var second = secondScope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        await second.SetUserAsync(Guid.CreateVersion7(), Ct); // reuses the idle connector (and its NpgsqlTransaction object)

        await firstScope.DisposeAsync(); // the container disposes the first unit of work again

        await second.SetUserAsync(Guid.CreateVersion7(), Ct);
        await second.CommitAsync(Ct);
    }

    [Fact]
    public async Task Dispose_is_idempotent_and_rolls_back_uncommitted_work()
    {
        var scope = _factory.Services.CreateAsyncScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        await unitOfWork.BeginAsync(Ct);

        await ((IAsyncDisposable)unitOfWork).DisposeAsync();
        await ((IAsyncDisposable)unitOfWork).DisposeAsync();
        await scope.DisposeAsync();

        await using var connection = new NpgsqlConnection(postgres.OwnerConnectionString);
        await connection.OpenAsync(Ct);
        await using var command = new NpgsqlCommand("SELECT count(*) FROM pg_stat_activity WHERE usename = 'nexora_app' AND state = 'idle in transaction'", connection);
        ((long)(await command.ExecuteScalarAsync(Ct))!).ShouldBe(0);
    }
}
