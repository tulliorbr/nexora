using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Nexora.Api.Health;
using Nexora.BuildingBlocks.Endpoints;
using Nexora.BuildingBlocks.Http;
using Nexora.BuildingBlocks.Persistence;
using Scalar.AspNetCore;

namespace Nexora.Api.Hosting;

/// <summary>Request pipeline in the order defined by specs/04-architecture §8.</summary>
internal static class Pipeline
{
    private const string DevToolsCsp = "default-src 'self' 'unsafe-inline' 'unsafe-eval' data: blob:; frame-ancestors 'none'";

    public static WebApplication UseNexoraPipeline(this WebApplication app)
    {
        app.UseForwardedHeaders();                       // 1
        app.UseExceptionHandler();                       // 2
        app.UseStatusCodePages();
        if (app.Environment.IsDevelopment())
        {
            // Scalar/OpenAPI UI needs a relaxed CSP; only in Development.
            app.Use(async (ctx, next) =>
            {
                if (ctx.Request.Path.StartsWithSegments("/scalar", StringComparison.Ordinal))
                {
                    ctx.Response.Headers.ContentSecurityPolicy = DevToolsCsp;
                }

                await next(ctx);
            });
        }
        else
        {
            app.UseHsts();
        }

        app.UseSecurityHeaders();                        // 3
        app.UseHttpsRedirection();
        if (HasSpa(app))
        {
            app.UseDefaultFiles();                       // 4
            app.UseStaticFiles();
        }

        app.UseRouting();                                // 5
        app.UseAuthentication();                         // 6–7 JWT cookie + active session (SessionValidator)
        app.UseRateLimiter();                            // 8
        app.UseNexoraAntiforgery();                      // 9 before any database access
        app.UseAuthorization();                          // 10
        return app;
    }

    public static WebApplication MapNexoraEndpoints(this WebApplication app)
    {
        app.MapOpenApi("/openapi/{documentName}.json").AllowAnonymous();
        if (app.Environment.IsDevelopment())
        {
            app.MapScalarApiReference("/scalar", o => o.WithTitle("Nexora API")).AllowAnonymous();
        }

        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
        app.MapHealthChecks("/health/ready", new HealthCheckOptions
        {
            Predicate = c => c.Tags.Contains(HealthTags.Ready),
            ResponseWriter = HealthResponseWriter.WriteAsync,
        }).AllowAnonymous();

        var api = app.MapGroup("/api/v1").WithUnitOfWork(); // 11: transaction per request
        api.MapRegisteredEndpoints();

        // Unknown /api routes must return ProblemDetails, never the SPA.
        app.Map("/api/{**path}", () => Nexora.BuildingBlocks.Results.Error.NotFound().ToProblem())
            .AllowAnonymous()
            .ExcludeFromDescription();

        if (HasSpa(app))
        {
            app.MapFallbackToFile("index.html").AllowAnonymous();
        }

        return app;
    }

    private static bool HasSpa(WebApplication app) =>
        app.Environment.WebRootFileProvider.GetFileInfo("index.html").Exists;
}
