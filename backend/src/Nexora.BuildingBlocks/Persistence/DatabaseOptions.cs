using System.ComponentModel.DataAnnotations;

namespace Nexora.BuildingBlocks.Persistence;

/// <summary>Connection strings per database role (specs/05-data-model §4.1).</summary>
public sealed class DatabaseOptions
{
    public const string SectionName = "ConnectionStrings";

    /// <summary>Role <c>nexora_app</c>: HTTP requests, subject to RLS.</summary>
    [Required]
    public string App { get; set; } = string.Empty;

    /// <summary>Role <c>nexora_system</c>: background workers and webhooks.</summary>
    [Required]
    public string System { get; set; } = string.Empty;
}
