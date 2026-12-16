using System.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Nexora.BuildingBlocks.Persistence;

/// <summary>
/// One database transaction per request, shared by every module DbContext (specs/04-architecture §9, ADR-001).
/// RLS context (<c>app.user_id</c>/<c>app.org_id</c>) is set with <c>set_config(..., true)</c> and therefore lives only
/// inside this transaction (ADR-003). Nothing is persisted unless <see cref="CommitAsync"/> is called.
/// </summary>
public interface IUnitOfWork
{
    /// <summary>Opens the connection (role <c>nexora_app</c>) and begins the transaction, if not started yet.</summary>
    Task BeginAsync(CancellationToken cancellationToken = default);

    /// <summary>Sets <c>app.user_id</c> for RLS policies for the rest of the transaction.</summary>
    Task SetUserAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Sets <c>app.org_id</c> for RLS policies for the rest of the transaction.</summary>
    Task SetOrganizationAsync(Guid organizationId, CancellationToken cancellationToken = default);

    /// <summary>Saves every enlisted DbContext (in enlistment order) and commits.</summary>
    Task CommitAsync(CancellationToken cancellationToken = default);
}

internal sealed class UnitOfWork(NpgsqlDataSource dataSource) : IUnitOfWork, IAsyncDisposable
{
    private readonly List<DbContext> _contexts = [];
    private NpgsqlTransaction? _transaction;
    private bool _completed;
    private bool _disposed;

    /// <summary>True when a DbContext joined this unit of work (the request touches the database).</summary>
    public bool HasParticipants => _contexts.Count > 0;

    /// <summary>Connection handed to module DbContexts; opened by <see cref="BeginAsync"/>.</summary>
    public NpgsqlConnection Connection { get; } = dataSource.CreateConnection();

    public async Task BeginAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_completed, this);
        if (_transaction is not null)
        {
            return;
        }

        await Connection.OpenAsync(cancellationToken);
        _transaction = await Connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        foreach (var context in _contexts)
        {
            await context.Database.UseTransactionAsync(_transaction, cancellationToken);
        }
    }

    public Task SetUserAsync(Guid userId, CancellationToken cancellationToken = default) =>
        SetConfigAsync("app.user_id", userId, cancellationToken);

    public Task SetOrganizationAsync(Guid organizationId, CancellationToken cancellationToken = default) =>
        SetConfigAsync("app.org_id", organizationId, cancellationToken);

    public async Task CommitAsync(CancellationToken cancellationToken = default)
    {
        await BeginAsync(cancellationToken);
        foreach (var context in _contexts)
        {
            await context.SaveChangesAsync(cancellationToken);
        }

        await _transaction!.CommitAsync(cancellationToken);
        _completed = true;
    }

    internal void Enlist(DbContext context)
    {
        // Contexts may be created (DI) before the transaction starts; they join it as soon as it exists.
        context.Database.AutoTransactionBehavior = AutoTransactionBehavior.Never;
        _contexts.Add(context);
        if (_transaction is not null)
        {
            context.Database.UseTransaction(_transaction);
        }
    }

    private async Task SetConfigAsync(string name, Guid value, CancellationToken cancellationToken)
    {
        await BeginAsync(cancellationToken);
        await using var command = Connection.CreateCommand();
        command.Transaction = _transaction;
        command.CommandText = "SELECT set_config($1, $2, true)";
        command.Parameters.Add(new NpgsqlParameter { Value = name });
        command.Parameters.Add(new NpgsqlParameter { Value = value.ToString() });
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        // Must be idempotent: the container disposes this instance once per registration that resolved it
        // (UnitOfWork and IUnitOfWork). Npgsql reuses NpgsqlTransaction objects per pooled connector, so disposing a
        // stale reference after the connection went back to the pool would roll back another request's transaction.
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _completed = true;
        var transaction = _transaction;
        _transaction = null;

        // Uncommitted work is rolled back by disposing the transaction (NFR-CON-01).
        if (transaction is not null)
        {
            await transaction.DisposeAsync();
        }

        await Connection.DisposeAsync();
    }
}
