using System.Net;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Options;
using Nexora.Api.Health;
using Nexora.BuildingBlocks;
using Nexora.BuildingBlocks.Http;
using Nexora.BuildingBlocks.Persistence;
using Nexora.BuildingBlocks.RateLimiting;
using Nexora.Modules.Audit;
using Nexora.Modules.Billing;
using Nexora.Modules.Identity;
using Nexora.Modules.Notifications;
using Nexora.Modules.Organizations;
using Nexora.Modules.Teams;

namespace Nexora.Api.Hosting;

internal static class ServiceRegistration
{
    public static WebApplicationBuilder AddNexoraServices(this WebApplicationBuilder builder)
    {
        var services = builder.Services;
        var configuration = builder.Configuration;

        services.AddProblemDetails(o => o.CustomizeProblemDetails = ProblemDetailsMapping.Customize);
        services.AddOpenApi("v1", o => o.AddDocumentTransformer((doc, _, _) =>
        {
            doc.Info.Title = "Nexora API";
            doc.Info.Version = "v1";
            doc.Info.Description = "Multi-tenant organization management API. See specs/12-api-contracts.";
            doc.Servers = []; // host-independent contract (contracts/openapi.json)
            return Task.CompletedTask;
        }).AddSchemaTransformer<ProblemDetailsSchemaTransformer>());

        services.Configure<ForwardedHeadersOptions>(o =>
        {
            // AUTH-007.FR-05: trust X-Forwarded-* only from configured proxies. With empty KnownProxies/KnownIPNetworks
            // the middleware would accept the header from ANY peer, so forwarding is disabled when none is configured.
            var proxies = configuration.GetSection("ForwardedHeaders:KnownProxies").Get<string[]>() ?? [];
            o.KnownProxies.Clear();
            o.KnownIPNetworks.Clear();
            foreach (var proxy in proxies)
            {
                o.KnownProxies.Add(IPAddress.Parse(proxy));
            }

            o.ForwardedHeaders = proxies.Length == 0
                ? ForwardedHeaders.None
                : ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            o.ForwardLimit = 1;
        });

        builder.AddNexoraTelemetry();

        services.AddNexoraBuildingBlocks(configuration);
        services.AddNexoraAntiforgery();
        services.AddNexoraRateLimiting(configuration);
        services
            .AddIdentityModule(configuration)
            .AddOrganizationsModule(configuration)
            .AddTeamsModule(configuration)
            .AddAuditModule(configuration)
            .AddBillingModule(configuration)
            .AddNotificationsModule(configuration);

        services.AddHealthChecks()
            .AddNpgSql(sp => sp.GetRequiredService<IOptions<DatabaseOptions>>().Value.App, name: "postgres", tags: [HealthTags.Ready])
            .AddCheck<MigrationsHealthCheck>("migrations", tags: [HealthTags.Ready]);

        return builder;
    }
}
