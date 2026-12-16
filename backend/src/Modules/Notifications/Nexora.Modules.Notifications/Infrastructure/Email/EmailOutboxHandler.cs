using System.Text.Json;
using Nexora.BuildingBlocks.Outbox;
using Nexora.Modules.Notifications.Contracts;

namespace Nexora.Modules.Notifications.Infrastructure.Email;

/// <summary>Sends <see cref="EmailMessage"/> outbox entries and scrubs bodies (which may hold token links) afterwards.</summary>
internal sealed class EmailOutboxHandler(IEmailSender sender) : IOutboxMessageHandler
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string Type => NotificationMessageTypes.Email;

    public async Task<string?> HandleAsync(string payload, CancellationToken cancellationToken)
    {
        var message = JsonSerializer.Deserialize<EmailMessage>(payload, JsonOptions)
            ?? throw new InvalidOperationException("E-mail payload is empty.");
        await sender.SendAsync(message, cancellationToken);
        return JsonSerializer.Serialize(message with { TextBody = "[scrubbed]", HtmlBody = null }, JsonOptions);
    }
}
