using System.Text.Json;
using Nexora.Modules.Notifications.Contracts;
using Nexora.Modules.Notifications.Infrastructure.Email;

namespace Nexora.UnitTests.Notifications;

public sealed class EmailOutboxHandlerTests
{
    [Fact]
    public async Task Sends_the_message_and_returns_a_payload_without_bodies()
    {
        var sender = new CapturingSender();
        var handler = new EmailOutboxHandler(sender);
        var payload = JsonSerializer.Serialize(
            new EmailMessage("ana@exemplo.com", "Verifique seu e-mail", "Link: https://localhost/verify-email#token=secret"),
            JsonSerializerOptions.Web);

        var scrubbed = await handler.HandleAsync(payload, TestContext.Current.CancellationToken);

        sender.Sent.ShouldHaveSingleItem().To.ShouldBe("ana@exemplo.com");
        scrubbed.ShouldNotBeNull();
        scrubbed.ShouldNotContain("secret");
        handler.Type.ShouldBe(NotificationMessageTypes.Email);
    }

    private sealed class CapturingSender : IEmailSender
    {
        public List<EmailMessage> Sent { get; } = [];

        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
        {
            Sent.Add(message);
            return Task.CompletedTask;
        }
    }
}
