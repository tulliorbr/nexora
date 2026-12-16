using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Nexora.BuildingBlocks.Results;

namespace Nexora.BuildingBlocks.Http;

/// <summary>Marks an endpoint authenticated by other means (e.g. signed payment webhooks) as exempt from CSRF checks.</summary>
public sealed class SkipAntiforgeryMetadata
{
    public static readonly SkipAntiforgeryMetadata Instance = new();
}

/// <summary>
/// CSRF protection for the same-origin SPA (AUTH README §2.4, ADR-005, NFR-SEC-04): a <c>__Host-</c> antiforgery cookie
/// plus the request token mirrored in the JS-readable <c>XSRF-TOKEN</c> cookie and sent back in <c>X-XSRF-TOKEN</c>.
/// Tokens are issued and validated for the anonymous principal on purpose (decision D-032): binding them to the user
/// would break <c>/auth/refresh</c> once the access token expires, and the pair is already bound to the browser by the
/// HttpOnly <c>__Host-</c> cookie, with <c>SameSite=Strict</c> as the first barrier.
/// </summary>
public static class Antiforgery
{
    public const string HeaderName = "X-XSRF-TOKEN";
    public const string RequestTokenCookie = "XSRF-TOKEN";
    public const string CookieTokenCookie = "__Host-nx_af";

    private static readonly ClaimsPrincipal Anonymous = new(new ClaimsIdentity());

    public static IServiceCollection AddNexoraAntiforgery(this IServiceCollection services) =>
        services.AddAntiforgery(o =>
        {
            o.HeaderName = HeaderName;
            o.Cookie.Name = CookieTokenCookie;
            o.Cookie.HttpOnly = true;
            o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            o.Cookie.SameSite = SameSiteMode.Strict;
            o.Cookie.Path = "/";
            o.SuppressXFrameOptionsHeader = true; // set by SecurityHeadersMiddleware
        });

    /// <summary>Issues (or renews) the token pair and writes the JS-readable request-token cookie.</summary>
    public static void IssueTokens(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var antiforgery = context.RequestServices.GetRequiredService<IAntiforgery>();
        var user = context.User;
        context.User = Anonymous;
        try
        {
            var tokens = antiforgery.GetAndStoreTokens(context);
            context.Response.Cookies.Append(RequestTokenCookie, tokens.RequestToken!, new CookieOptions
            {
                HttpOnly = false,
                Secure = true,
                SameSite = SameSiteMode.Strict,
                Path = "/",
                IsEssential = true,
            });
        }
        finally
        {
            context.User = user;
        }
    }

    public static TBuilder SkipAntiforgery<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder =>
        builder.WithMetadata(SkipAntiforgeryMetadata.Instance);

    /// <summary>Validates every unsafe request under <c>/api</c> before any database access (specs/04-architecture §8).</summary>
    public static IApplicationBuilder UseNexoraAntiforgery(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            if (RequiresValidation(context))
            {
                var antiforgery = context.RequestServices.GetRequiredService<IAntiforgery>();
                var user = context.User;
                context.User = Anonymous;
                bool valid;
                try
                {
                    valid = await antiforgery.IsRequestValidAsync(context);
                }
                finally
                {
                    context.User = user;
                }

                if (!valid)
                {
                    var error = new Error("csrf.invalid", "Token de segurança ausente ou inválido. Recarregue a página.", ErrorKind.Validation);
                    await error.ToProblem().ExecuteAsync(context);
                    return;
                }
            }

            await next(context);
        });

    private static bool RequiresValidation(HttpContext context) =>
        context.Request.Path.StartsWithSegments("/api", StringComparison.Ordinal)
        && !(HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method)
            || HttpMethods.IsOptions(context.Request.Method) || HttpMethods.IsTrace(context.Request.Method))
        && context.GetEndpoint()?.Metadata.GetMetadata<SkipAntiforgeryMetadata>() is null;
}
