using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nexora.BuildingBlocks.Persistence;

namespace Nexora.Modules.Audit.Infrastructure;

/// <summary>Row of <c>audit.audit_events</c> (specs/05-data-model §3.4). Append-only.</summary>
internal sealed class AuditEvent
{
    public Guid Id { get; init; }

    public string Scope { get; init; } = string.Empty;

    public Guid? OrganizationId { get; init; }

    public Guid? SubjectUserId { get; init; }

    public string ActorType { get; init; } = string.Empty;

    public Guid? ActorUserId { get; init; }

    public string? ActorDisplay { get; init; }

    public string Action { get; init; } = string.Empty;

    public string ResourceType { get; init; } = string.Empty;

    public string? ResourceId { get; init; }

    public DateTimeOffset OccurredAt { get; init; }

    public IPAddress? Ip { get; init; }

    public string? TraceId { get; init; }

    public string Metadata { get; init; } = "{}";
}

internal sealed class AuditDbContext(DbContextOptions<AuditDbContext> options) : DbContext(options)
{
    public DbSet<AuditEvent> Events => Set<AuditEvent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) => AuditModelConfiguration.Apply(modelBuilder);
}

/// <summary>Entity configuration shared by the runtime context and the aggregated migrations model.</summary>
public static class AuditModelConfiguration
{
    public static void Apply(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.ApplyConfiguration(new AuditEventConfiguration());
    }

    private sealed class AuditEventConfiguration : IEntityTypeConfiguration<AuditEvent>
    {
        public void Configure(EntityTypeBuilder<AuditEvent> builder)
        {
            builder.ToTable("audit_events", SchemaNames.Audit, t =>
            {
                t.HasCheckConstraint("ck_audit_events_scope", "scope IN ('organization','user')");
                t.HasCheckConstraint("ck_audit_events_scope_target",
                    "(scope = 'organization' AND organization_id IS NOT NULL) OR (scope = 'user' AND subject_user_id IS NOT NULL)");
                t.HasCheckConstraint("ck_audit_events_actor_type", "actor_type IN ('user','system','payment_provider')");
                t.HasCheckConstraint("ck_audit_events_action", "action ~ '^[a-z_]+\\.[a-z_]+$'");
                // Safety net only: AUD-001.BR-04 (4 KB of serialized JSON) is enforced by AuditLog before insert.
                // pg_column_size measures the jsonb binary form, which can exceed the JSON text size, hence the margin.
                t.HasCheckConstraint("ck_audit_events_metadata_size", "pg_column_size(metadata) <= 8192");
            });
            builder.HasKey(e => e.Id);
            builder.Property(e => e.Id).ValueGeneratedNever();
            builder.Property(e => e.Scope).HasMaxLength(20).IsRequired();
            builder.Property(e => e.ActorType).HasMaxLength(20).IsRequired();
            builder.Property(e => e.ActorDisplay).HasMaxLength(100);
            builder.Property(e => e.Action).HasMaxLength(64).IsRequired();
            builder.Property(e => e.ResourceType).HasMaxLength(32).IsRequired();
            builder.Property(e => e.ResourceId).HasMaxLength(64);
            builder.Property(e => e.Ip).HasColumnType("inet");
            builder.Property(e => e.TraceId).HasMaxLength(32);
            builder.Property(e => e.Metadata).HasColumnType("jsonb").HasDefaultValueSql("'{}'::jsonb").IsRequired();

            builder.HasIndex(e => new { e.OrganizationId, e.OccurredAt, e.Id })
                .IsDescending(false, true, true)
                .HasDatabaseName("ix_audit_events_org_cursor");
            builder.HasIndex(e => new { e.OrganizationId, e.Action, e.OccurredAt })
                .IsDescending(false, false, true)
                .HasDatabaseName("ix_audit_events_org_action");
            builder.HasIndex(e => new { e.OrganizationId, e.ActorUserId, e.OccurredAt })
                .IsDescending(false, false, true)
                .HasDatabaseName("ix_audit_events_org_actor");
            builder.HasIndex(e => new { e.OrganizationId, e.ResourceType, e.ResourceId })
                .HasDatabaseName("ix_audit_events_org_resource");
            builder.HasIndex(e => new { e.SubjectUserId, e.OccurredAt })
                .IsDescending(false, true)
                .HasFilter("scope = 'user'")
                .HasDatabaseName("ix_audit_events_subject_user");
        }
    }
}
