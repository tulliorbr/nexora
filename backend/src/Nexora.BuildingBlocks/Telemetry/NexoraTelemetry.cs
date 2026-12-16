using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Nexora.BuildingBlocks.Telemetry;

/// <summary>Shared OpenTelemetry sources (specs/13-observability).</summary>
public static class NexoraTelemetry
{
    public const string ServiceName = "nexora-api";
    public const string SourceName = "Nexora";

    public static readonly ActivitySource ActivitySource = new(SourceName);

    public static readonly Meter Meter = new(SourceName);

    public static readonly Counter<long> OutboxProcessed =
        Meter.CreateCounter<long>("nexora.outbox.processed", description: "Outbox messages processed, by type and result.");

    public static readonly Counter<long> RateLimited =
        Meter.CreateCounter<long>("nexora.auth.rate_limited", description: "Requests rejected by rate limiting, by policy.");
}
