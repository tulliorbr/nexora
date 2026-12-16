using System;
using System.Net;
using Microsoft.EntityFrameworkCore.Migrations;
using Nexora.Migrations.Sql;

#nullable disable

namespace Nexora.Migrations.Migrations
{
    /// <inheritdoc />
    public partial class IdentityAndAudit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "audit");

            migrationBuilder.EnsureSchema(
                name: "identity");

            migrationBuilder.CreateTable(
                name: "audit_events",
                schema: "audit",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    scope = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: true),
                    subject_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    actor_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    actor_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    actor_display = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    action = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    resource_type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    resource_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ip = table.Column<IPAddress>(type: "inet", nullable: true),
                    trace_id = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    metadata = table.Column<string>(type: "jsonb", nullable: false, defaultValueSql: "'{}'::jsonb")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_audit_events", x => x.id);
                    table.CheckConstraint("ck_audit_events_action", "action ~ '^[a-z_]+\\.[a-z_]+$'");
                    table.CheckConstraint("ck_audit_events_actor_type", "actor_type IN ('user','system','payment_provider')");
                    table.CheckConstraint("ck_audit_events_metadata_size", "pg_column_size(metadata) <= 8192");
                    table.CheckConstraint("ck_audit_events_scope", "scope IN ('organization','user')");
                    table.CheckConstraint("ck_audit_events_scope_target", "(scope = 'organization' AND organization_id IS NOT NULL) OR (scope = 'user' AND subject_user_id IS NOT NULL)");
                });

            migrationBuilder.CreateTable(
                name: "users",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    email_normalized = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    email_verified = table.Column<bool>(type: "boolean", nullable: false),
                    password_hash = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                    display_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    security_stamp = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    failed_login_count = table.Column<int>(type: "integer", nullable: false),
                    lockout_end = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    lockout_count = table.Column<int>(type: "integer", nullable: false),
                    lockout_notified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    terms_version = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    terms_accepted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    last_active_organization_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_users", x => x.id);
                    table.CheckConstraint("ck_users_active_verified", "status <> 'Active' OR email_verified");
                    table.CheckConstraint("ck_users_display_name", "char_length(display_name) BETWEEN 1 AND 100");
                    table.CheckConstraint("ck_users_status", "status IN ('PendingVerification','Active','Deleted')");
                });

            migrationBuilder.CreateTable(
                name: "sessions",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    auth_method = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    device_label = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    user_agent = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                    created_ip = table.Column<IPAddress>(type: "inet", nullable: true),
                    last_ip = table.Column<IPAddress>(type: "inet", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    last_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    idle_expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    absolute_expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    revoked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    revoke_reason = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sessions", x => x.id);
                    table.CheckConstraint("ck_sessions_auth_method", "auth_method IN ('password','google')");
                    table.CheckConstraint("ck_sessions_expiry", "idle_expires_at <= absolute_expires_at");
                    table.CheckConstraint("ck_sessions_revoke_reason", "revoke_reason IN ('logout','user_revoked','password_reset','password_changed','refresh_reuse','session_limit','account_deleted')");
                    table.CheckConstraint("ck_sessions_revoked_consistency", "(revoked_at IS NULL) = (revoke_reason IS NULL)");
                    table.ForeignKey(
                        name: "fk_sessions_users_user_id",
                        column: x => x.user_id,
                        principalSchema: "identity",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "user_tokens",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    purpose = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    token_hash = table.Column<byte[]>(type: "bytea", nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    consumed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_user_tokens", x => x.id);
                    table.CheckConstraint("ck_user_tokens_hash", "octet_length(token_hash) = 32");
                    table.CheckConstraint("ck_user_tokens_purpose", "purpose IN ('EmailVerification','PasswordReset')");
                    table.ForeignKey(
                        name: "fk_user_tokens_users_user_id",
                        column: x => x.user_id,
                        principalSchema: "identity",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "refresh_tokens",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    session_id = table.Column<Guid>(type: "uuid", nullable: false),
                    token_hash = table.Column<byte[]>(type: "bytea", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    used_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    replaced_by_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_refresh_tokens", x => x.id);
                    table.CheckConstraint("ck_refresh_tokens_hash", "octet_length(token_hash) = 32");
                    table.ForeignKey(
                        name: "fk_refresh_tokens_refresh_tokens_replaced_by_id",
                        column: x => x.replaced_by_id,
                        principalSchema: "identity",
                        principalTable: "refresh_tokens",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_refresh_tokens_sessions_session_id",
                        column: x => x.session_id,
                        principalSchema: "identity",
                        principalTable: "sessions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_audit_events_org_action",
                schema: "audit",
                table: "audit_events",
                columns: new[] { "organization_id", "action", "occurred_at" },
                descending: new[] { false, false, true });

            migrationBuilder.CreateIndex(
                name: "ix_audit_events_org_actor",
                schema: "audit",
                table: "audit_events",
                columns: new[] { "organization_id", "actor_user_id", "occurred_at" },
                descending: new[] { false, false, true });

            migrationBuilder.CreateIndex(
                name: "ix_audit_events_org_cursor",
                schema: "audit",
                table: "audit_events",
                columns: new[] { "organization_id", "occurred_at", "id" },
                descending: new[] { false, true, true });

            migrationBuilder.CreateIndex(
                name: "ix_audit_events_org_resource",
                schema: "audit",
                table: "audit_events",
                columns: new[] { "organization_id", "resource_type", "resource_id" });

            migrationBuilder.CreateIndex(
                name: "ix_audit_events_subject_user",
                schema: "audit",
                table: "audit_events",
                columns: new[] { "subject_user_id", "occurred_at" },
                descending: new[] { false, true },
                filter: "scope = 'user'");

            migrationBuilder.CreateIndex(
                name: "ix_refresh_tokens_replaced_by_id",
                schema: "identity",
                table: "refresh_tokens",
                column: "replaced_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_refresh_tokens_session_id",
                schema: "identity",
                table: "refresh_tokens",
                column: "session_id");

            migrationBuilder.CreateIndex(
                name: "ix_refresh_tokens_session_id1",
                schema: "identity",
                table: "refresh_tokens",
                column: "session_id",
                unique: true,
                filter: "used_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ux_refresh_tokens_token_hash",
                schema: "identity",
                table: "refresh_tokens",
                column: "token_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_sessions_absolute_expires_at",
                schema: "identity",
                table: "sessions",
                column: "absolute_expires_at");

            migrationBuilder.CreateIndex(
                name: "ix_sessions_user_active",
                schema: "identity",
                table: "sessions",
                columns: new[] { "user_id", "last_seen_at" },
                descending: new[] { false, true },
                filter: "revoked_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_user_tokens_active",
                schema: "identity",
                table: "user_tokens",
                columns: new[] { "user_id", "purpose" },
                filter: "consumed_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_user_tokens_expires_at",
                schema: "identity",
                table: "user_tokens",
                column: "expires_at");

            migrationBuilder.CreateIndex(
                name: "ux_user_tokens_token_hash",
                schema: "identity",
                table: "user_tokens",
                column: "token_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_users_pending_created",
                schema: "identity",
                table: "users",
                columns: new[] { "status", "created_at" },
                filter: "status = 'PendingVerification'");

            migrationBuilder.CreateIndex(
                name: "ux_users_email_normalized",
                schema: "identity",
                table: "users",
                column: "email_normalized",
                unique: true);

            // Least-privilege grants (NFR-MIG-04). identity.* has no RLS: rows are always reached by user id or token hash.
            migrationBuilder.Sql($"""
                GRANT SELECT, INSERT, UPDATE ON identity.users, identity.user_tokens, identity.sessions, identity.refresh_tokens TO {RoleNames.App};
                GRANT SELECT, UPDATE, DELETE ON identity.users, identity.user_tokens, identity.sessions, identity.refresh_tokens TO {RoleNames.System};
                """);

            // audit.audit_events: append-only for the app; RLS by org or by subject user (AUD-001.FR-05/FR-06, DATA-000 §4.3).
            migrationBuilder.Sql($"""
                GRANT SELECT, INSERT ON audit.audit_events TO {RoleNames.App};
                GRANT SELECT, UPDATE, DELETE ON audit.audit_events TO {RoleNames.System};
                ALTER TABLE audit.audit_events ENABLE ROW LEVEL SECURITY;
                ALTER TABLE audit.audit_events FORCE ROW LEVEL SECURITY;
                CREATE POLICY read_events ON audit.audit_events FOR SELECT TO {RoleNames.App}
                  USING (organization_id = infra.current_org_id()
                         OR (scope = 'user' AND subject_user_id = infra.current_user_id()));
                CREATE POLICY insert_events ON audit.audit_events FOR INSERT TO {RoleNames.App}
                  WITH CHECK ((scope = 'organization' AND organization_id = infra.current_org_id())
                           OR (scope = 'user' AND organization_id IS NULL AND subject_user_id = infra.current_user_id()));
                CREATE POLICY system_all ON audit.audit_events TO {RoleNames.System} USING (true) WITH CHECK (true);
                CREATE POLICY owner_all ON audit.audit_events TO {RoleNames.Owner} USING (true) WITH CHECK (true);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "audit_events",
                schema: "audit");

            migrationBuilder.DropTable(
                name: "refresh_tokens",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "user_tokens",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "sessions",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "users",
                schema: "identity");
        }
    }
}
