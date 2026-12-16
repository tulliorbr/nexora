using Nexora.Modules.Notifications.Contracts;

namespace Nexora.Modules.Notifications.Infrastructure.Email;

/// <summary>Delivers an e-mail. Production/dev: SMTP (Mailpit locally). Tests: in-memory capture.</summary>
internal interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}
