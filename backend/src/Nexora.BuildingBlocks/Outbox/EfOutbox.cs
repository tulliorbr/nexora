using System.Diagnostics;
using System.Text.Json;
using Nexora.BuildingBlocks.Ids;
using Nexora.BuildingBlocks.Persistence;

namespace Nexora.BuildingBlocks.Outbox;

/// <summary>Adds messages to the request's <see cref="InfraDbContext"/>; they are saved with the unit of work.</summary>
internal sealed class EfOutbox(InfraDbContext db, IIdGenerator ids, TimeProvider clock) : IOutbox
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public void Enqueue(string type, object payload, Guid? organizationId = null)
    {
        var json = JsonSerializer.Serialize(payload, payload.GetType(), JsonOptions);
        var traceParent = Activity.Current?.Id;
        db.OutboxMessages.Add(OutboxMessage.Create(ids.NewId(), type, json, clock.GetUtcNow(), organizationId, traceParent));
    }
}
