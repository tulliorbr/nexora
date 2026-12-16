using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Configurations;
using Microsoft.EntityFrameworkCore;
using Nexora.Migrations;
using Npgsql;
using Respawn;
using Testcontainers.PostgreSql;
using Xunit;

namespace Nexora.TestKit;

/// <summary>
/// Real PostgreSQL 18 in a container (never an in-memory substitute). Roles are created by the same
/// infra/postgres/init/01-roles.sh used by Compose; migrations are applied as <c>nexora_owner</c> and the
/// application connects as <c>nexora_app</c>/<c>nexora_system</c> (specs/05-data-model §5).
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private const string Database = "nexora";
    private const string OwnerPassword = "owner-test-pw";
    private const string AppPassword = "app-test-pw";
    private const string SystemPassword = "system-test-pw";
    private const UnixFileModes Unix755 = UnixFileModes.UserRead | UnixFileModes.UserWrite | UnixFileModes.UserExecute
        | UnixFileModes.GroupRead | UnixFileModes.GroupExecute | UnixFileModes.OtherRead | UnixFileModes.OtherExecute;

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:18-alpine")
        .WithDatabase(Database)
        .WithEnvironment("NEXORA_OWNER_PASSWORD", OwnerPassword)
        .WithEnvironment("NEXORA_APP_PASSWORD", AppPassword)
        .WithEnvironment("NEXORA_SYSTEM_PASSWORD", SystemPassword)
        .WithResourceMapping(
            File.ReadAllBytes(RepositoryPaths.Combine("infra", "postgres", "init", "01-roles.sh")),
            FilePath.Of("/docker-entrypoint-initdb.d/01-roles.sh"),
            fileMode: Unix755)
        .Build();

    private Respawner? _respawner;

    public string SuperuserConnectionString => _container.GetConnectionString();

    public string OwnerConnectionString => ConnectionFor("nexora_owner", OwnerPassword);

    public string AppConnectionString => ConnectionFor("nexora_app", AppPassword);

    public string SystemConnectionString => ConnectionFor("nexora_system", SystemPassword);

    public async ValueTask InitializeAsync()
    {
        await _container.StartAsync();
        await using (var db = MigrationsDbContext.Create(OwnerConnectionString))
        {
            await db.Database.MigrateAsync();
        }

        await using var connection = new NpgsqlConnection(OwnerConnectionString);
        await connection.OpenAsync();
        _respawner = await Respawner.CreateAsync(connection, new RespawnerOptions
        {
            DbAdapter = DbAdapter.Postgres,
            SchemasToInclude = ["identity", "orgs", "teams", "audit", "billing", "infra"],
            TablesToIgnore = [new Respawn.Graph.Table("infra", "__ef_migrations_history")],
        });
    }

    /// <summary>Deletes all data (keeps schema and migrations history). Call at the start of each test class/test.</summary>
    public async Task ResetAsync()
    {
        await using var connection = new NpgsqlConnection(OwnerConnectionString);
        await connection.OpenAsync();
        await _respawner!.ResetAsync(connection);
    }

    public async ValueTask DisposeAsync() => await _container.DisposeAsync();

    private string ConnectionFor(string user, string password) =>
        new NpgsqlConnectionStringBuilder(_container.GetConnectionString())
        {
            Username = user,
            Password = password,
            Database = Database,
        }.ConnectionString;
}
