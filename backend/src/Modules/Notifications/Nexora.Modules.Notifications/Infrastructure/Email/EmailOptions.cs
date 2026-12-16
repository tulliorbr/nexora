using System.ComponentModel.DataAnnotations;

namespace Nexora.Modules.Notifications.Infrastructure.Email;

internal sealed class EmailOptions
{
    public const string SectionName = "Email";

    [Required]
    public string From { get; set; } = "Nexora <no-reply@nexora.local>";

    [Required]
    public string PublicBaseUrl { get; set; } = "https://localhost:5173";

    public SmtpOptions Smtp { get; set; } = new();
}

internal sealed class SmtpOptions
{
    [Required]
    public string Host { get; set; } = "localhost";

    [Range(1, 65535)]
    public int Port { get; set; } = 1025;

    public string? User { get; set; }

    public string? Password { get; set; }

    public bool UseTls { get; set; }
}
