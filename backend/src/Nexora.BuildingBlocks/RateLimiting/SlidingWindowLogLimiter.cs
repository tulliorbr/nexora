using System.Threading.RateLimiting;

namespace Nexora.BuildingBlocks.RateLimiting;

/// <summary>
/// Exact sliding-window limiter driven by an injectable <see cref="TimeProvider"/> (NFR-ENV-04). The built-in limiters
/// replenish on an internal timer, which cannot be controlled by tests; memory per partition is bounded by the permit limit.
/// </summary>
internal sealed class SlidingWindowLogLimiter(int permitLimit, TimeSpan window, TimeProvider clock) : RateLimiter
{
    private readonly Queue<DateTimeOffset> _hits = new();
    private readonly Lock _lock = new();
    private DateTimeOffset _lastActivity = clock.GetUtcNow();

    public override TimeSpan? IdleDuration
    {
        get
        {
            lock (_lock)
            {
                Prune(clock.GetUtcNow());
                return _hits.Count == 0 ? clock.GetUtcNow() - _lastActivity : null;
            }
        }
    }

    public override RateLimiterStatistics? GetStatistics()
    {
        lock (_lock)
        {
            Prune(clock.GetUtcNow());
            return new RateLimiterStatistics { CurrentAvailablePermits = permitLimit - _hits.Count };
        }
    }

    protected override RateLimitLease AttemptAcquireCore(int permitCount)
    {
        lock (_lock)
        {
            var now = clock.GetUtcNow();
            _lastActivity = now;
            Prune(now);
            if (_hits.Count + permitCount <= permitLimit)
            {
                for (var i = 0; i < permitCount; i++)
                {
                    _hits.Enqueue(now);
                }

                return Lease.Acquired;
            }

            var retryAfter = _hits.Count > 0 ? _hits.Peek() + window - now : window;
            return new Lease(false, retryAfter < TimeSpan.FromSeconds(1) ? TimeSpan.FromSeconds(1) : retryAfter);
        }
    }

    protected override ValueTask<RateLimitLease> AcquireAsyncCore(int permitCount, CancellationToken cancellationToken) =>
        ValueTask.FromResult(AttemptAcquireCore(permitCount));

    private void Prune(DateTimeOffset now)
    {
        while (_hits.Count > 0 && _hits.Peek() <= now - window)
        {
            _hits.Dequeue();
        }
    }

    private sealed class Lease(bool acquired, TimeSpan? retryAfter) : RateLimitLease
    {
        public static readonly Lease Acquired = new(true, null);

        public override bool IsAcquired => acquired;

        public override IEnumerable<string> MetadataNames =>
            retryAfter is null ? [] : [MetadataName.RetryAfter.Name];

        public override bool TryGetMetadata(string metadataName, out object? metadata)
        {
            if (retryAfter is not null && metadataName == MetadataName.RetryAfter.Name)
            {
                metadata = retryAfter.Value;
                return true;
            }

            metadata = null;
            return false;
        }
    }
}
