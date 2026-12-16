using System.Diagnostics.Metrics;
using Nexora.BuildingBlocks.Telemetry;

namespace Nexora.Modules.Identity.Infrastructure;

/// <summary>AUTH-007.FR-06 metrics. Labels never carry e-mails or user ids.</summary>
internal static class IdentityMetrics
{
    private static readonly Counter<long> LoginAttempts =
        NexoraTelemetry.Meter.CreateCounter<long>("nexora.auth.login.attempts", description: "Login attempts by result.");

    private static readonly Counter<long> Lockouts =
        NexoraTelemetry.Meter.CreateCounter<long>("nexora.auth.lockouts", description: "Accounts locked after repeated failures.");

    public static void LoginAttempt(string result) => LoginAttempts.Add(1, new KeyValuePair<string, object?>("result", result));

    public static void Lockout() => Lockouts.Add(1);
}
