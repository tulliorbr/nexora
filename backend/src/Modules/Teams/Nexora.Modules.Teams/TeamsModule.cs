using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Nexora.BuildingBlocks.Endpoints;

namespace Nexora.Modules.Teams;

/// <summary>Composition root of the Teams module (TEAM-*). Everything else in the module is internal.</summary>
public static class TeamsModule
{
    public static IServiceCollection AddTeamsModule(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        services.AddEndpointsFrom(typeof(TeamsModule).Assembly);
        return services;
    }
}
