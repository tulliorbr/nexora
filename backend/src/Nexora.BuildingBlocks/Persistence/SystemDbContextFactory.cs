using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Nexora.BuildingBlocks.Persistence;

/// <summary>
/// Creates contexts bound to the <c>nexora_system</c> role. Only workers, jobs and webhook processing may depend on
/// this type (enforced by architecture tests; specs/05-data-model §4.1).
/// </summary>
public sealed class SystemDbContextFactory(IOptions<DatabaseOptions> options)
{
    public InfraDbContext CreateInfra()
    {
        var builder = new DbContextOptionsBuilder<InfraDbContext>();
        builder.UseNexoraNpgsql(options.Value.System);
        return new InfraDbContext(builder.Options);
    }
}
