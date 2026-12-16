using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Nexora.BuildingBlocks.Http;
using Nexora.BuildingBlocks.Results;
using Nexora.Modules.Identity.Contracts;

namespace Nexora.Modules.Identity.Infrastructure;

/// <summary>Raised when the access token is well-formed but its session is no longer active (AUTH-006.FR-08).</summary>
internal sealed class SessionInvalidException() : SecurityTokenValidationException("Session is no longer active.");

internal static class AuthenticationSetup
{
    public static IServiceCollection AddNexoraAuthentication(this IServiceCollection services)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<SigningKeyRing, IOptions<JwtOptions>>((o, keys, jwt) =>
            {
                o.MapInboundClaims = false;
                o.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Value.Issuer,
                    ValidAudience = jwt.Value.Audience,
                    IssuerSigningKeys = keys.ValidationKeys,
                    ValidAlgorithms = [SecurityAlgorithms.EcdsaSha256], // rejects alg=none and algorithm confusion
                    RequireSignedTokens = true,
                    RequireExpirationTime = true,
                    // Expiry is checked in OnTokenValidated against the injectable TimeProvider (NFR-ENV-04).
                    ValidateLifetime = false,
                    NameClaimType = NexoraClaims.Subject,
                };
                o.Events = new JwtBearerEvents
                {
                    // The token lives only in the HttpOnly cookie; Authorization headers are ignored.
                    OnMessageReceived = context =>
                    {
                        context.Token = context.Request.Cookies[AuthCookies.AccessToken];
                        return Task.CompletedTask;
                    },
                    OnTokenValidated = ValidateExpiryAndSessionAsync,
                    OnChallenge = WriteChallengeAsync,
                    OnForbidden = context =>
                        new Error("authz.forbidden", "Você não tem permissão para esta ação.", ErrorKind.Forbidden)
                            .ToProblem().ExecuteAsync(context.HttpContext),
                };
            });

        // Secure by default: endpoints must opt out explicitly with AllowAnonymous (NFR-SEC-02).
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        return services;
    }

    private static async Task ValidateExpiryAndSessionAsync(TokenValidatedContext context)
    {
        var services = context.HttpContext.RequestServices;
        var now = services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;
        if (context.SecurityToken is not JsonWebToken token || token.ValidTo <= now)
        {
            context.Fail(new SecurityTokenExpiredException("Access token expired."));
            return;
        }

        if (!Guid.TryParse(token.GetClaim(NexoraClaims.SessionId)?.Value, out var sessionId)
            || !Guid.TryParse(token.Subject, out _))
        {
            context.Fail(new SecurityTokenValidationException("Missing sub/sid."));
            return;
        }

        var validator = services.GetRequiredService<SessionValidator>();
        if (!await validator.IsActiveAsync(sessionId, context.HttpContext.RequestAborted))
        {
            context.Fail(new SessionInvalidException());
        }
    }

    private static Task WriteChallengeAsync(JwtBearerChallengeContext context)
    {
        context.HandleResponse();
        var error = context.AuthenticateFailure switch
        {
            SecurityTokenExpiredException => new Error("auth.token_expired", "Sua sessão expirou. Renovando…", ErrorKind.Unauthorized),
            SessionInvalidException => new Error("auth.session_invalid", "Sua sessão foi encerrada. Entre novamente.", ErrorKind.Unauthorized),
            _ => new Error("auth.unauthenticated", "Autenticação necessária.", ErrorKind.Unauthorized),
        };
        if (context.AuthenticateFailure is SessionInvalidException)
        {
            AuthCookies.Clear(context.Response);
        }

        return error.ToProblem().ExecuteAsync(context.HttpContext);
    }
}

internal sealed class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public bool IsAuthenticated => accessor.HttpContext?.User.Identity?.IsAuthenticated == true;

    public Guid UserId => Guid.Parse(Claim(NexoraClaims.Subject));

    public Guid SessionId => Guid.Parse(Claim(NexoraClaims.SessionId));

    private string Claim(string type) =>
        IsAuthenticated
            ? accessor.HttpContext!.User.FindFirst(type)?.Value ?? throw new InvalidOperationException($"Claim '{type}' missing.")
            : throw new InvalidOperationException("The current request is not authenticated.");
}

internal sealed class NoUserOrganizations : IUserOrganizations
{
    public Task<IReadOnlyList<UserOrganization>> ListActiveAsync(Guid userId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<UserOrganization>>([]);
}
