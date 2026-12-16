using Microsoft.Extensions.Time.Testing;
using Nexora.BuildingBlocks.Ids;

namespace Nexora.UnitTests.BuildingBlocks;

public sealed class IdGeneratorTests
{
    [Fact]
    public void Generates_version_7_ids_ordered_by_time()
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero));
        var generator = new UuidV7IdGenerator(clock);

        var first = generator.NewId();
        clock.Advance(TimeSpan.FromMilliseconds(5));
        var second = generator.NewId();

        first.Version.ShouldBe(7);
        string.CompareOrdinal(first.ToString(), second.ToString()).ShouldBeLessThan(0);
    }
}
