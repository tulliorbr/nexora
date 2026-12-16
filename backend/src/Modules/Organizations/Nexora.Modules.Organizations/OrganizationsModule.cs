using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Nexora.BuildingBlocks.Endpoints;

namespace Nexora.Modules.Organizations;

/// <summary>Composition root of the Organizations module (TEN-*, MEM-*, AUTHZ-*). Everything else in the module is internal.</summary>
public static class OrganizationsModule
{
    public static IServiceCollection AddOrganizationsModule(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        services.AddEndpointsFrom(typeof(OrganizationsModule).Assembly);
        return services;
    }
}
