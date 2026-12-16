using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Nexora.BuildingBlocks.Endpoints;
using Nexora.BuildingBlocks.Persistence;
using Nexora.Modules.Audit.Contracts;
using Nexora.Modules.Audit.Infrastructure;

namespace Nexora.Modules.Audit;

/// <summary>Composition root of the Audit module (AUD-*). Everything else in the module is internal.</summary>
public static class AuditModule
{
    public static IServiceCollection AddAuditModule(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        services.AddHttpContextAccessor();
        services.AddModuleDbContext<AuditDbContext>(o => new AuditDbContext(o));
        services.AddScoped<IAuditLog, AuditLog>();
        services.AddEndpointsFrom(typeof(AuditModule).Assembly);
        return services;
    }
}
