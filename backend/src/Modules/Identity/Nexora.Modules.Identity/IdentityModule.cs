using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Nexora.BuildingBlocks.Endpoints;
using Nexora.BuildingBlocks.Persistence;
using Nexora.BuildingBlocks.Validation;
using Nexora.Modules.Identity.Application;
using Nexora.Modules.Identity.Contracts;
using Nexora.Modules.Identity.Infrastructure;

namespace Nexora.Modules.Identity;

/// <summary>Composition root of the Identity module (AUTH-001…010). Everything else in the module is internal.</summary>
public static class IdentityModule
{
    public static IServiceCollection AddIdentityModule(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        services.AddOptions<PasswordHashingOptions>()
            .Bind(configuration.GetSection(PasswordHashingOptions.SectionName))
            .Validate<IHostEnvironment>(
                (o, env) => o.Iterations >= 210_000 || (env.IsEnvironment("Test") && o.Iterations >= 1_000),
                "Identity:Password:Iterations must be at least 210000 (NFR-SEC-05).")
            .ValidateOnStart();
        services.AddOptions<TermsOptions>().Bind(configuration.GetSection(TermsOptions.SectionName)).ValidateDataAnnotations().ValidateOnStart();
        services.AddOptions<JwtOptions>().Bind(configuration.GetSection(JwtOptions.SectionName)).ValidateDataAnnotations().ValidateOnStart();
        services.AddOptions<IdentityCleanupOptions>().Bind(configuration.GetSection(IdentityCleanupOptions.SectionName));
        services.AddOptions<SessionOptions>().Bind(configuration.GetSection(SessionOptions.SectionName)).ValidateDataAnnotations().ValidateOnStart();

        services.AddMemoryCache();
        services.AddHttpContextAccessor();
        services.AddModuleDbContext<IdentityDbContext>(o => new IdentityDbContext(o));
        services.AddSingleton<PasswordHashing>();
        services.AddSingleton<SigningKeyRing>();
        services.AddSingleton<AccessTokenIssuer>();
        services.AddSingleton<SessionValidator>();
        services.AddScoped<ICurrentUser, CurrentUser>();
        services.TryAddScoped<IUserOrganizations, NoUserOrganizations>();
        services.AddNexoraAuthentication();

        services.AddScoped<SessionIssuer>();
        services.AddScoped<SignupHandler>();
        services.AddScoped<VerifyEmailHandler>();
        services.AddScoped<ResendVerificationHandler>();
        services.AddScoped<LoginHandler>();
        services.AddScoped<LogoutHandler>();
        services.AddScoped<MeHandler>();
        services.AddScoped<ForgotPasswordHandler>();
        services.AddScoped<ResetPasswordHandler>();
        services.AddScoped<ChangePasswordHandler>();

        services.AddSingleton<IdentityCleanupJob>();
        services.AddHostedService(sp => sp.GetRequiredService<IdentityCleanupJob>());

        services.AddNexoraValidators(typeof(IdentityModule).Assembly);
        services.AddEndpointsFrom(typeof(IdentityModule).Assembly);
        return services;
    }
}
