using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Nexora.BuildingBlocks.Endpoints;

namespace Nexora.Modules.Billing;

/// <summary>Composition root of the Billing module (BIL-*). Everything else in the module is internal.</summary>
public static class BillingModule
{
    public static IServiceCollection AddBillingModule(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        services.AddEndpointsFrom(typeof(BillingModule).Assembly);
        return services;
    }
}
