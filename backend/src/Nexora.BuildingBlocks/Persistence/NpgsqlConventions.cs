using Microsoft.EntityFrameworkCore;
using Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure;

namespace Nexora.BuildingBlocks.Persistence;

public static class NpgsqlConventions
{
    /// <summary>Common EF Core/Npgsql options: snake_case names and the single migrations history table.</summary>
    public static DbContextOptionsBuilder UseNexoraNpgsql(
        this DbContextOptionsBuilder builder,
        string connectionString,
        Action<NpgsqlDbContextOptionsBuilder>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder
            .UseNpgsql(connectionString, npgsql =>
            {
                npgsql.MigrationsHistoryTable(SchemaNames.MigrationsHistoryTable, SchemaNames.Infra);
                configure?.Invoke(npgsql);
            })
            .UseSnakeCaseNamingConvention();
        return builder;
    }

    /// <summary>Same conventions over an existing connection (the request's unit of work).</summary>
    public static DbContextOptionsBuilder UseNexoraNpgsql(this DbContextOptionsBuilder builder, System.Data.Common.DbConnection connection)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder
            .UseNpgsql(connection, npgsql => npgsql.MigrationsHistoryTable(SchemaNames.MigrationsHistoryTable, SchemaNames.Infra))
            .UseSnakeCaseNamingConvention();
        return builder;
    }
}
