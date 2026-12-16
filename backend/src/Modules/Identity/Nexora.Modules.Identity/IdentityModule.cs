using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Nexora.BuildingBlocks.Endpoints;

namespace Nexora.Modules.Identity;

/// <summary>Composition root of the Identity module (AUTH-001…010). Everything else in the module is internal.</summary>
public static class IdentityModule
{
    public static IServiceCollection AddIdentityModule(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        services.AddEndpointsFrom(typeof(IdentityModule).Assembly);
        return services;
    }
}
