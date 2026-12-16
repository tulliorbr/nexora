using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Nexora.BuildingBlocks.Persistence;

/// <summary>
/// Creates contexts bound to the <c>nexora_system</c> role. Only workers, jobs and webhook processing may depend on
/// this type (enforced by architecture tests; specs/05-data-model §4.1).
/// </summary>
public sealed class SystemDbContextFactory(IOptions<DatabaseOptions> options)
{
    public InfraDbContext CreateInfra() => Create<InfraDbContext>(o => new InfraDbContext(o));

    /// <summary>Creates a module context on the system connection (the caller owns and disposes it).</summary>
    public TContext Create<TContext>(Func<DbContextOptions<TContext>, TContext> factory)
        where TContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(factory);
        var builder = new DbContextOptionsBuilder<TContext>();
        builder.UseNexoraNpgsql(options.Value.System);
        return factory(builder.Options);
    }
}
