namespace Nexora.BuildingBlocks.Ids;

/// <summary>Generates identifiers. Production uses UUIDv7 (time-ordered); tests may inject deterministic ids.</summary>
public interface IIdGenerator
{
    Guid NewId();
}

internal sealed class UuidV7IdGenerator(TimeProvider timeProvider) : IIdGenerator
{
    public Guid NewId() => Guid.CreateVersion7(timeProvider.GetUtcNow());
}
