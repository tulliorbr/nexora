namespace Nexora.Migrations.Sql;

/// <summary>Database roles (specs/05-data-model §4.1). Created by infra/postgres/init/01-roles.sh.</summary>
internal static class RoleNames
{
    public const string Owner = "nexora_owner";
    public const string App = "nexora_app";
    public const string System = "nexora_system";
}
