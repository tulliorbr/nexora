using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Nexora.BuildingBlocks.Persistence;
using Nexora.Modules.Audit.Infrastructure;
using Nexora.Modules.Identity.Infrastructure;

namespace Nexora.Migrations;

/// <summary>
/// Aggregates the entity configurations of every module into one model and one migrations history
/// (specs/05-data-model §5). Runtime code uses per-module contexts; only migrations use this one.
/// </summary>
public sealed class MigrationsDbContext(DbContextOptions<MigrationsDbContext> options) : DbContext(options)
{
    public static MigrationsDbContext Create(string connectionString)
    {
        var builder = new DbContextOptionsBuilder<MigrationsDbContext>();
        builder.UseNexoraNpgsql(connectionString, o => o.MigrationsAssembly(typeof(MigrationsDbContext).Assembly.GetName().Name));
        return new MigrationsDbContext(builder.Options);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.ApplyConfiguration(new OutboxMessageConfiguration());
        IdentityModelConfiguration.Apply(modelBuilder);
        AuditModelConfiguration.Apply(modelBuilder);
    }
}

/// <summary>Design-time factory for <c>dotnet ef</c>. Uses NEXORA_MIGRATIONS_CONNECTION or a local placeholder.</summary>
public sealed class MigrationsDbContextFactory : IDesignTimeDbContextFactory<MigrationsDbContext>
{
    public MigrationsDbContext CreateDbContext(string[] args) =>
        MigrationsDbContext.Create(
            Environment.GetEnvironmentVariable("NEXORA_MIGRATIONS_CONNECTION")
            ?? "Host=localhost;Port=5432;Database=nexora;Username=nexora_owner");
}
