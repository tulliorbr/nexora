using System.Threading.RateLimiting;
using Microsoft.Extensions.Time.Testing;
using Nexora.BuildingBlocks.RateLimiting;

namespace Nexora.UnitTests.BuildingBlocks;

/// <summary>AUTH-007.FR-01 / NFR-ENV-04: limits driven by an injectable clock.</summary>
public sealed class SlidingWindowLogLimiterTests
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Permits_up_to_the_limit_then_rejects_with_retry_after()
    {
        using var limiter = new SlidingWindowLogLimiter(3, TimeSpan.FromMinutes(1), _clock);
        for (var i = 0; i < 3; i++)
        {
            limiter.AttemptAcquire().IsAcquired.ShouldBeTrue();
            _clock.Advance(TimeSpan.FromSeconds(10));
        }

        using var rejected = limiter.AttemptAcquire();

        rejected.IsAcquired.ShouldBeFalse();
        rejected.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter).ShouldBeTrue();
        retryAfter.ShouldBe(TimeSpan.FromSeconds(30)); // oldest hit (t=0) leaves the window at t=60
    }

    [Fact]
    public void Window_slides_with_the_clock()
    {
        using var limiter = new SlidingWindowLogLimiter(2, TimeSpan.FromMinutes(1), _clock);
        limiter.AttemptAcquire().IsAcquired.ShouldBeTrue();
        _clock.Advance(TimeSpan.FromSeconds(30));
        limiter.AttemptAcquire().IsAcquired.ShouldBeTrue();
        limiter.AttemptAcquire().IsAcquired.ShouldBeFalse();

        _clock.Advance(TimeSpan.FromSeconds(31));

        limiter.AttemptAcquire().IsAcquired.ShouldBeTrue();
        limiter.AttemptAcquire().IsAcquired.ShouldBeFalse();
    }
}
