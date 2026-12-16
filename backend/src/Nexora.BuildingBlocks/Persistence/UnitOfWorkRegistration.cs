using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Nexora.BuildingBlocks.Persistence;

public static class UnitOfWorkRegistration
{
    /// <summary>
    /// Registers a module DbContext bound to the request's <see cref="IUnitOfWork"/> connection and transaction.
    /// Module contexts never open their own connections (specs/04-architecture §9).
    /// </summary>
    public static IServiceCollection AddModuleDbContext<TContext>(
        this IServiceCollection services,
        Func<DbContextOptions<TContext>, TContext> factory)
        where TContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(factory);
        services.AddScoped(sp =>
        {
            var unitOfWork = sp.GetRequiredService<UnitOfWork>();
            var builder = new DbContextOptionsBuilder<TContext>();
            builder.UseNexoraNpgsql(unitOfWork.Connection);
            var context = factory(builder.Options);
            unitOfWork.Enlist(context);
            return context;
        });
        return services;
    }

    internal static IServiceCollection AddUnitOfWork(this IServiceCollection services)
    {
        services.AddSingleton(sp => NpgsqlDataSource.Create(sp.GetRequiredService<IOptions<DatabaseOptions>>().Value.App));
        services.AddScoped<UnitOfWork>();
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<UnitOfWork>());
        return services;
    }

    /// <summary>
    /// Endpoint filter for API groups: begins the transaction before the handler runs (when it uses the database), so every query of the
    /// request happens inside it (RLS GUCs are transaction-local; without them policies fail closed).
    /// </summary>
    public static TBuilder WithUnitOfWork<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder
    {
        builder.AddEndpointFilter(async (context, next) =>
        {
            // Handler dependencies are resolved before filters run, so enlisted contexts reveal database use.
            var unitOfWork = context.HttpContext.RequestServices.GetRequiredService<UnitOfWork>();
            if (unitOfWork.HasParticipants)
            {
                await unitOfWork.BeginAsync(context.HttpContext.RequestAborted);
            }

            return await next(context);
        });
        return builder;
    }
}
