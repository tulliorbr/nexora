namespace Nexora.BuildingBlocks.Outbox;

/// <summary>
/// Side effect recorded in the same transaction as the business operation and processed later
/// by <see cref="OutboxProcessor"/> (ADR-007, table <c>infra.outbox_messages</c>).
/// </summary>
public sealed class OutboxMessage
{
    public const int MaxLastErrorLength = 2000;

    private OutboxMessage() { }

    public Guid Id { get; private set; }

    public string Type { get; private set; } = string.Empty;

    public string Payload { get; private set; } = "{}";

    public Guid? OrganizationId { get; private set; }

    public string? TraceParent { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset AvailableAt { get; private set; }

    public int Attempts { get; private set; }

    public string? LastError { get; private set; }

    public DateTimeOffset? ProcessedAt { get; private set; }

    public DateTimeOffset? DeadLetteredAt { get; private set; }

    public static OutboxMessage Create(Guid id, string type, string payload, DateTimeOffset now, Guid? organizationId, string? traceParent)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(type);
        ArgumentException.ThrowIfNullOrWhiteSpace(payload);
        return new OutboxMessage
        {
            Id = id,
            Type = type,
            Payload = payload,
            OrganizationId = organizationId,
            TraceParent = traceParent,
            CreatedAt = now,
            AvailableAt = now,
        };
    }

    /// <summary>Marks the message processed, optionally replacing the payload with a scrubbed version (data-model §6.3).</summary>
    public void MarkProcessed(DateTimeOffset now, string? scrubbedPayload)
    {
        ProcessedAt = now;
        Attempts++;
        LastError = null;
        if (scrubbedPayload is not null)
        {
            Payload = scrubbedPayload;
        }
    }

    public void MarkFailed(DateTimeOffset now, string error, OutboxRetryPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(policy);
        Attempts++;
        LastError = error.Length > MaxLastErrorLength ? error[..MaxLastErrorLength] : error;
        if (Attempts >= policy.MaxAttempts)
        {
            DeadLetteredAt = now;
        }
        else
        {
            AvailableAt = now + policy.DelayForAttempt(Attempts);
        }
    }
}
