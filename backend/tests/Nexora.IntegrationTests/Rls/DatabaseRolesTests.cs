using Nexora.TestKit;
using Npgsql;

namespace Nexora.IntegrationTests.Rls;

/// <summary>specs/05-data-model §4 and §7: roles without BYPASSRLS, least privilege, fail-closed GUCs without pool leakage.</summary>
public sealed class DatabaseRolesTests(PostgresFixture postgres)
{
    [Fact]
    public async Task No_nexora_role_is_superuser_or_bypasses_rls()
    {
        await using var connection = new NpgsqlConnection(postgres.SuperuserConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(
            "SELECT rolname, rolsuper, rolbypassrls FROM pg_roles WHERE rolname LIKE 'nexora_%' ORDER BY rolname", connection);
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);

        var roles = new List<string>();
        while (await reader.ReadAsync(TestContext.Current.CancellationToken))
        {
            roles.Add(reader.GetString(0));
            reader.GetBoolean(1).ShouldBeFalse($"{reader.GetString(0)} must not be superuser");
            reader.GetBoolean(2).ShouldBeFalse($"{reader.GetString(0)} must not have BYPASSRLS");
        }

        roles.ShouldBe(["nexora_app", "nexora_owner", "nexora_system"]);
    }

    [Fact]
    public async Task App_role_owns_no_tables()
    {
        var count = await ScalarAsync<long>(postgres.SuperuserConnectionString,
            "SELECT count(*) FROM pg_tables WHERE tableowner = 'nexora_app'");

        count.ShouldBe(0);
    }

    [Fact]
    public async Task App_role_can_enqueue_but_not_read_the_outbox()
    {
        var ex = await Should.ThrowAsync<PostgresException>(() =>
            ScalarAsync<long>(postgres.AppConnectionString, "SELECT count(*) FROM infra.outbox_messages"));

        ex.SqlState.ShouldBe(PostgresErrorCodes.InsufficientPrivilege);
    }

    [Fact]
    public async Task Tenant_context_is_null_without_guc_fail_closed()
    {
        var orgId = await ScalarAsync<object>(postgres.AppConnectionString, "SELECT infra.current_org_id()");

        orgId.ShouldBe(DBNull.Value);
    }

    [Fact]
    public async Task Transaction_local_guc_does_not_leak_to_the_next_pooled_use()
    {
        var builder = new NpgsqlConnectionStringBuilder(postgres.AppConnectionString) { MaxPoolSize = 1 };
        await using var dataSource = NpgsqlDataSource.Create(builder.ConnectionString);
        var orgId = Guid.CreateVersion7();

        await using (var connection = await dataSource.OpenConnectionAsync(TestContext.Current.CancellationToken))
        await using (var tx = await connection.BeginTransactionAsync(TestContext.Current.CancellationToken))
        {
            await using var set = new NpgsqlCommand("SELECT set_config('app.org_id', @org, true)", connection, tx);
            set.Parameters.AddWithValue("org", orgId.ToString());
            await set.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
            await using var read = new NpgsqlCommand("SELECT infra.current_org_id()", connection, tx);
            ((Guid)(await read.ExecuteScalarAsync(TestContext.Current.CancellationToken))!).ShouldBe(orgId);
            await tx.CommitAsync(TestContext.Current.CancellationToken);
        }

        await using (var connection = await dataSource.OpenConnectionAsync(TestContext.Current.CancellationToken))
        {
            await using var read = new NpgsqlCommand("SELECT infra.current_org_id()", connection);
            (await read.ExecuteScalarAsync(TestContext.Current.CancellationToken)).ShouldBe(DBNull.Value);
        }
    }

    private static async Task<T> ScalarAsync<T>(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        return (T)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;
    }
}
