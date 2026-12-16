using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Nexora.BuildingBlocks.Endpoints;

namespace Nexora.Modules.Audit;

/// <summary>Composition root of the Audit module (AUD-*). Everything else in the module is internal.</summary>
public static class AuditModule
{
    public static IServiceCollection AddAuditModule(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        services.AddEndpointsFrom(typeof(AuditModule).Assembly);
        return services;
    }
}
