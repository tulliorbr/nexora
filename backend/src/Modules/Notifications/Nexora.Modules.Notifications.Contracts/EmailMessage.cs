namespace Nexora.Modules.Notifications.Contracts;

/// <summary>
/// Payload of an outbox message of type <see cref="NotificationMessageTypes.Email"/>.
/// Bodies may contain one-time links; they are removed from the stored payload after delivery (data-model §6.3).
/// </summary>
public sealed record EmailMessage(string To, string Subject, string TextBody, string? HtmlBody = null, string? Template = null);

public static class NotificationMessageTypes
{
    public const string Email = "email.send";
}
