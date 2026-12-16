namespace Nexora.Modules.Audit.Contracts;

public enum AuditScope
{
    Organization,
    User,
}

public enum AuditActorType
{
    User,
    System,
    PaymentProvider,
}

/// <summary>Catalog entry: action name, scope, resource type and the metadata keys it may carry (AUD-001 §5.1).</summary>
public sealed record AuditAction(string Name, AuditScope Scope, string ResourceType, IReadOnlySet<string> AllowedMetadata)
{
    public override string ToString() => Name;
}

/// <summary>Who performed the action. <see cref="DisplayName"/> is the name at the time of the event (AUD-001.BR-02).</summary>
public sealed record AuditActor(AuditActorType Type, Guid? UserId, string? DisplayName)
{
    public static AuditActor User(Guid userId, string displayName) => new(AuditActorType.User, userId, displayName);

    public static AuditActor System { get; } = new(AuditActorType.System, null, "Sistema");
}

/// <summary>
/// Records audit events in the current unit of work: they are committed or rolled back together with the business
/// change (AUD-001.FR-01/FR-08). Metadata outside the action's allowlist throws in Development/Test and is dropped
/// with a warning elsewhere (FR-03).
/// </summary>
public interface IAuditLog
{
    /// <summary>
    /// Records a user-scoped event (identity, privacy). The transaction must have <c>app.user_id</c> set to
    /// <paramref name="subjectUserId"/>, otherwise RLS rejects the insert (fail closed).
    /// </summary>
    void RecordUserEvent(
        AuditAction action,
        Guid subjectUserId,
        AuditActor actor,
        string? resourceId,
        IReadOnlyDictionary<string, object?>? metadata = null);
}
