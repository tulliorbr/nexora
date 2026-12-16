using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Nexora.Migrations.Sql;

#nullable disable

namespace Nexora.Migrations.Migrations
{
    /// <inheritdoc />
    public partial class InitialInfrastructure : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "infra");

            migrationBuilder.CreateTable(
                name: "outbox_messages",
                schema: "infra",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    payload = table.Column<string>(type: "jsonb", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: true),
                    traceparent = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    available_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    attempts = table.Column<int>(type: "integer", nullable: false),
                    last_error = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    processed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    dead_lettered_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_outbox_messages", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_outbox_messages_pending",
                schema: "infra",
                table: "outbox_messages",
                column: "available_at",
                filter: "processed_at IS NULL AND dead_lettered_at IS NULL");

            // Module schemas (data-model §1). Tables arrive with each module's migrations.
            migrationBuilder.Sql("""
                CREATE SCHEMA IF NOT EXISTS identity;
                CREATE SCHEMA IF NOT EXISTS orgs;
                CREATE SCHEMA IF NOT EXISTS teams;
                CREATE SCHEMA IF NOT EXISTS audit;
                CREATE SCHEMA IF NOT EXISTS billing;
                """);

            // RLS session context helpers (data-model §4.2). STABLE, not SECURITY DEFINER.
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION infra.current_org_id() RETURNS uuid LANGUAGE sql STABLE AS
                $$ SELECT NULLIF(current_setting('app.org_id', true), '')::uuid $$;
                CREATE OR REPLACE FUNCTION infra.current_user_id() RETURNS uuid LANGUAGE sql STABLE AS
                $$ SELECT NULLIF(current_setting('app.user_id', true), '')::uuid $$;
                REVOKE ALL ON FUNCTION infra.current_org_id(), infra.current_user_id() FROM PUBLIC;
                """);

            // Least-privilege grants (NFR-MIG-04). The app role can only enqueue; the system role processes.
            migrationBuilder.Sql($"""
                REVOKE ALL ON SCHEMA public FROM PUBLIC;
                GRANT USAGE ON SCHEMA infra, identity, orgs, teams, audit, billing TO {RoleNames.App}, {RoleNames.System};
                GRANT EXECUTE ON FUNCTION infra.current_org_id(), infra.current_user_id() TO {RoleNames.App}, {RoleNames.System};
                GRANT SELECT ON infra.__ef_migrations_history TO {RoleNames.App}, {RoleNames.System};
                GRANT INSERT ON infra.outbox_messages TO {RoleNames.App};
                GRANT SELECT, UPDATE, DELETE ON infra.outbox_messages TO {RoleNames.System};
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP FUNCTION IF EXISTS infra.current_org_id();
                DROP FUNCTION IF EXISTS infra.current_user_id();
                DROP SCHEMA IF EXISTS billing;
                DROP SCHEMA IF EXISTS audit;
                DROP SCHEMA IF EXISTS teams;
                DROP SCHEMA IF EXISTS orgs;
                DROP SCHEMA IF EXISTS identity;
                """);

            migrationBuilder.DropTable(
                name: "outbox_messages",
                schema: "infra");
        }
    }
}
