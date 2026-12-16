using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Nexora.BuildingBlocks.Ids;
using Nexora.BuildingBlocks.Outbox;
using Nexora.BuildingBlocks.Persistence;

namespace Nexora.BuildingBlocks;

public static class BuildingBlocksRegistration
{
    public static IServiceCollection AddNexoraBuildingBlocks(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<IIdGenerator, UuidV7IdGenerator>();

        services.AddOptions<DatabaseOptions>()
            .Bind(configuration.GetSection(DatabaseOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddOptions<OutboxOptions>().Bind(configuration.GetSection(OutboxOptions.SectionName));

        services.AddUnitOfWork();
        services.AddModuleDbContext<InfraDbContext>(o => new InfraDbContext(o));
        services.AddSingleton<SystemDbContextFactory>();
        services.AddScoped<IOutbox, EfOutbox>();
        services.AddSingleton<OutboxProcessor>();
        services.AddHostedService(sp => sp.GetRequiredService<OutboxProcessor>());
        return services;
    }
}
