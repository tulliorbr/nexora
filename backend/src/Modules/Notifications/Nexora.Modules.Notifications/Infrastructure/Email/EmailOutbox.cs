using Microsoft.Extensions.Options;
using Nexora.BuildingBlocks.Outbox;
using Nexora.Modules.Notifications.Contracts;

namespace Nexora.Modules.Notifications.Infrastructure.Email;

internal sealed class EmailOutbox(IOutbox outbox, IOptions<EmailOptions> options) : IEmailOutbox
{
    public void Enqueue(EmailTemplate email) =>
        outbox.Enqueue(NotificationMessageTypes.Email, EmailRenderer.Render(email, options.Value.PublicBaseUrl));
}
