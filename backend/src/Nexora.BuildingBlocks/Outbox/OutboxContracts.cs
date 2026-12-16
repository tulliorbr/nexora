namespace Nexora.BuildingBlocks.Outbox;

/// <summary>Enqueues side effects into the current unit of work (same transaction as the business change).</summary>
public interface IOutbox
{
    void Enqueue(string type, object payload, Guid? organizationId = null);
}

/// <summary>Processes one outbox message type. Must be idempotent: a message may be delivered more than once.</summary>
public interface IOutboxMessageHandler
{
    string Type { get; }

    /// <returns>An optional scrubbed payload to persist after success (e.g. without tokenized links), or <c>null</c>.</returns>
    Task<string?> HandleAsync(string payload, CancellationToken cancellationToken);
}
