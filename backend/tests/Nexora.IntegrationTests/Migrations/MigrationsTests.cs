using Microsoft.EntityFrameworkCore;
using Nexora.Migrations;
using Nexora.TestKit;

namespace Nexora.IntegrationTests.Migrations;

/// <summary>NFR-MIG-02: all migrations apply from scratch on PostgreSQL 18 and the model has no pending changes.</summary>
public sealed class MigrationsTests(PostgresFixture postgres)
{
    [Fact]
    public async Task All_migrations_are_applied()
    {
        await using var db = MigrationsDbContext.Create(postgres.OwnerConnectionString);

        (await db.Database.GetPendingMigrationsAsync(TestContext.Current.CancellationToken)).ShouldBeEmpty();
        (await db.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken)).ShouldNotBeEmpty();
    }

    [Fact]
    public async Task Model_has_no_changes_missing_a_migration()
    {
        await using var db = MigrationsDbContext.Create(postgres.OwnerConnectionString);

        db.Database.HasPendingModelChanges().ShouldBeFalse("run 'dotnet ef migrations add' for the model changes");
    }
}
