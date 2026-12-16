namespace Nexora.Modules.Identity.Domain;

/// <summary>AUTH-007.FR-02: 10 consecutive failures lock for 15 min; each further lockout doubles, capped at 24 h.</summary>
internal static class LockoutPolicy
{
    public const int FailureThreshold = 10;
    public static readonly TimeSpan BaseDuration = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan MaxDuration = TimeSpan.FromHours(24);

    /// <summary>The owner is e-mailed at most once per window (AUTH-007.FR-03/AC-05).</summary>
    public static readonly TimeSpan NotificationWindow = TimeSpan.FromHours(24);

    /// <param name="lockoutNumber">1 for the first lockout, 2 for the second consecutive one, …</param>
    public static TimeSpan Duration(int lockoutNumber)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(lockoutNumber, 1);
        var exponent = Math.Min(lockoutNumber - 1, 16);
        var duration = TimeSpan.FromTicks(BaseDuration.Ticks * (1L << exponent));
        return duration > MaxDuration ? MaxDuration : duration;
    }
}
