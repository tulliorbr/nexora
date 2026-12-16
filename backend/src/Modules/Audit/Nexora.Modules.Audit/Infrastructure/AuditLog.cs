using System.Diagnostics;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Nexora.BuildingBlocks.Ids;
using Nexora.Modules.Audit.Contracts;

namespace Nexora.Modules.Audit.Infrastructure;

/// <summary>Thrown in Development/Test when an event carries metadata outside its allowlist (AUD-001.FR-03).</summary>
public sealed class AuditMetadataException(string message) : InvalidOperationException(message);

internal sealed partial class AuditLog(
    AuditDbContext db,
    IIdGenerator ids,
    TimeProvider clock,
    IHttpContextAccessor httpContextAccessor,
    IHostEnvironment environment,
    ILogger<AuditLog> logger) : IAuditLog
{
    internal const int MaxMetadataBytes = 4096; // AUD-001.BR-04
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public void RecordUserEvent(
        AuditAction action,
        Guid subjectUserId,
        AuditActor actor,
        string? resourceId,
        IReadOnlyDictionary<string, object?>? metadata = null)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(actor);
        if (action.Scope != AuditScope.User)
        {
            throw new InvalidOperationException($"Audit action '{action.Name}' is not user-scoped.");
        }

        db.Events.Add(new AuditEvent
        {
            Id = ids.NewId(),
            Scope = "user",
            SubjectUserId = subjectUserId,
            ActorType = ToColumn(actor.Type),
            ActorUserId = actor.UserId,
            ActorDisplay = actor.DisplayName,
            Action = action.Name,
            ResourceType = action.ResourceType,
            ResourceId = resourceId,
            OccurredAt = clock.GetUtcNow(),
            Ip = httpContextAccessor.HttpContext?.Connection.RemoteIpAddress,
            TraceId = Activity.Current?.TraceId.ToString(),
            Metadata = SerializeMetadata(action, metadata),
        });
    }

    private string SerializeMetadata(AuditAction action, IReadOnlyDictionary<string, object?>? metadata)
    {
        if (metadata is null || metadata.Count == 0)
        {
            return "{}";
        }

        var allowed = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var (key, value) in metadata)
        {
            if (action.AllowedMetadata.Contains(key))
            {
                allowed[key] = value;
                continue;
            }

            if (environment.IsDevelopment() || environment.IsEnvironment("Test"))
            {
                throw new AuditMetadataException($"Metadata key '{key}' is not allowed for audit action '{action.Name}'.");
            }

            LogDroppedKey(action.Name, key);
        }

        var json = JsonSerializer.Serialize(allowed, JsonOptions);
        if (System.Text.Encoding.UTF8.GetByteCount(json) > MaxMetadataBytes)
        {
            throw new AuditMetadataException($"Metadata for audit action '{action.Name}' exceeds {MaxMetadataBytes} bytes.");
        }

        return json;
    }

    private static string ToColumn(AuditActorType type) => type switch
    {
        AuditActorType.User => "user",
        AuditActorType.System => "system",
        AuditActorType.PaymentProvider => "payment_provider",
        _ => throw new ArgumentOutOfRangeException(nameof(type)),
    };

    [LoggerMessage(Level = LogLevel.Warning, Message = "Dropped audit metadata key {Key} not allowed for action {Action}")]
    private partial void LogDroppedKey(string action, string key);
}
