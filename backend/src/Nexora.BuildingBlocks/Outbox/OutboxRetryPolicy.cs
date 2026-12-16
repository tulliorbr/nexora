namespace Nexora.BuildingBlocks.Outbox;

/// <summary>Exponential backoff: 1 s, 4 s, 16 s, … capped at <see cref="MaxDelay"/> (specs/04-architecture §10).</summary>
public sealed class OutboxRetryPolicy
{
    public int MaxAttempts { get; init; } = 8;

    public TimeSpan BaseDelay { get; init; } = TimeSpan.FromSeconds(1);

    public TimeSpan MaxDelay { get; init; } = TimeSpan.FromMinutes(10);

    /// <param name="failedAttempts">Number of attempts already made (≥ 1).</param>
    public TimeSpan DelayForAttempt(int failedAttempts)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(failedAttempts, 1);
        var factor = Math.Pow(4, failedAttempts - 1);
        var delay = TimeSpan.FromTicks((long)Math.Min(BaseDelay.Ticks * factor, MaxDelay.Ticks));
        return delay;
    }
}
