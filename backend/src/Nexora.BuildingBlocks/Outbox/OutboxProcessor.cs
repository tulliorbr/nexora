using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Nexora.BuildingBlocks.Persistence;
using Nexora.BuildingBlocks.Telemetry;

namespace Nexora.BuildingBlocks.Outbox;

public sealed class OutboxOptions
{
    public const string SectionName = "Outbox";

    public bool Enabled { get; set; } = true;

    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(2);

    public int BatchSize { get; set; } = 20;
}

/// <summary>
/// Polls <c>infra.outbox_messages</c> with <c>FOR UPDATE SKIP LOCKED</c> using the <c>nexora_system</c> role,
/// dispatches each message to its handler and applies retry/dead-letter (ADR-007, NFR-AVL-02).
/// </summary>
public sealed partial class OutboxProcessor(
    IServiceScopeFactory scopeFactory,
    IOptions<OutboxOptions> options,
    TimeProvider clock,
    ILogger<OutboxProcessor> logger) : BackgroundService
{
    private readonly OutboxRetryPolicy _retryPolicy = new();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            int processed;
            try
            {
                processed = await ProcessBatchAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogBatchFailed(logger, ex);
                processed = 0;
            }

            if (processed == 0)
            {
                try
                {
                    await Task.Delay(options.Value.PollInterval, clock, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
        }
    }

    /// <summary>Processes one batch. Public for deterministic integration tests.</summary>
    public async Task<int> ProcessBatchAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<SystemDbContextFactory>().CreateInfra();
        await using var _ = db;
        var handlers = scope.ServiceProvider.GetServices<IOutboxMessageHandler>().ToDictionary(h => h.Type, StringComparer.Ordinal);

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var now = clock.GetUtcNow();
        var batch = await db.OutboxMessages
            .FromSqlInterpolated($"""
                SELECT * FROM infra.outbox_messages
                WHERE processed_at IS NULL AND dead_lettered_at IS NULL AND available_at <= {now}
                ORDER BY available_at
                LIMIT {options.Value.BatchSize}
                FOR UPDATE SKIP LOCKED
                """)
            .ToListAsync(cancellationToken);

        foreach (var message in batch)
        {
            using var activity = StartActivity(message);
            if (!handlers.TryGetValue(message.Type, out var handler))
            {
                message.MarkFailed(clock.GetUtcNow(), $"No handler registered for type '{message.Type}'.", _retryPolicy);
                Record(message, "no_handler");
                continue;
            }

            try
            {
                var scrubbed = await handler.HandleAsync(message.Payload, cancellationToken);
                message.MarkProcessed(clock.GetUtcNow(), scrubbed);
                Record(message, "processed");
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Only the exception type and message are stored: handlers must not put secrets in exception messages.
                message.MarkFailed(clock.GetUtcNow(), $"{ex.GetType().Name}: {ex.Message}", _retryPolicy);
                activity?.SetStatus(ActivityStatusCode.Error, ex.GetType().Name);
                LogMessageFailed(logger, message.Id, message.Type, message.Attempts, ex.GetType().Name);
                Record(message, message.DeadLetteredAt is null ? "retry" : "dead_lettered");
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return batch.Count;
    }

    private static Activity? StartActivity(OutboxMessage message)
    {
        ActivityContext.TryParse(message.TraceParent, null, out var parent);
        var activity = NexoraTelemetry.ActivitySource.StartActivity("outbox.process", ActivityKind.Consumer, parent);
        activity?.SetTag("nexora.outbox.type", message.Type);
        activity?.SetTag("nexora.outbox.message_id", message.Id);
        return activity;
    }

    private static void Record(OutboxMessage message, string result) =>
        NexoraTelemetry.OutboxProcessed.Add(1, new("type", message.Type), new("result", result));

    [LoggerMessage(Level = LogLevel.Error, Message = "Outbox batch failed")]
    private static partial void LogBatchFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Outbox message {MessageId} of type {Type} failed (attempt {Attempts}): {ErrorType}")]
    private static partial void LogMessageFailed(ILogger logger, Guid messageId, string type, int attempts, string errorType);
}
