using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Nexora.BuildingBlocks.Endpoints;
using Nexora.BuildingBlocks.Outbox;
using Nexora.Modules.Notifications.Infrastructure.Email;

namespace Nexora.Modules.Notifications;

/// <summary>Composition root of the Notifications module (ADR-007).</summary>
public static class NotificationsModule
{
    public static IServiceCollection AddNotificationsModule(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        services.AddOptions<EmailOptions>()
            .Bind(configuration.GetSection(EmailOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.TryAddSingleton<IEmailSender, SmtpEmailSender>();
        services.AddScoped<IOutboxMessageHandler, EmailOutboxHandler>();
        services.AddScoped<Contracts.IEmailOutbox, EmailOutbox>();
        services.AddEndpointsFrom(typeof(NotificationsModule).Assembly);
        return services;
    }
}
