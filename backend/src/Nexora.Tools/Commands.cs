using System.CommandLine;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Nexora.Migrations;

namespace Nexora.Tools;

internal static class Commands
{
    /// <summary>Applies all pending migrations using the <c>nexora_owner</c> connection (specs/05-data-model §5).</summary>
    public static Command Migrate()
    {
        var command = new Command("migrate", "Apply pending EF Core migrations (role nexora_owner).");
        command.SetAction(async (_, ct) =>
        {
            await using var db = MigrationsDbContext.Create(MigrationsConnection());
            var pending = (await db.Database.GetPendingMigrationsAsync(ct)).ToList();
            await db.Database.MigrateAsync(ct);
            await Console.Out.WriteLineAsync($"Applied {pending.Count} migration(s).");
            return 0;
        });
        return command;
    }

    /// <summary>Idempotent development seed (data-model §6.1). Populated as modules gain data (M1+).</summary>
    public static Command Seed()
    {
        var command = new Command("seed", "Idempotent development seed (Development only).");
        command.SetAction(async (_, ct) =>
        {
            await using var db = MigrationsDbContext.Create(MigrationsConnection());
            if ((await db.Database.GetPendingMigrationsAsync(ct)).Any())
            {
                await Console.Error.WriteLineAsync("Pending migrations: run 'migrate' first.");
                return 1;
            }

            await Console.Out.WriteLineAsync("Seed: nothing to seed yet (no module data in M0).");
            return 0;
        });
        return command;
    }

    /// <summary>Generates an ES256 (P-256) signing key for access tokens (ADR-002).</summary>
    public static Command Keys()
    {
        var generate = new Command("generate", "Generate an ES256 signing key as JSON for Authentication:Jwt:SigningKeys.");
        generate.SetAction(_ =>
        {
            using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            var json = JsonSerializer.Serialize(new
            {
                Kid = $"k-{DateTime.UtcNow:yyyyMMdd}-{Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(4))}",
                PrivateKeyPem = key.ExportPkcs8PrivateKeyPem(),
                Status = "Active",
            });
            Console.WriteLine(json);
            return 0;
        });
        var keys = new Command("keys", "Signing key utilities.");
        keys.Subcommands.Add(generate);
        return keys;
    }

    private static string MigrationsConnection()
    {
        var configuration = new ConfigurationBuilder()
            .AddUserSecrets(typeof(Commands).Assembly, optional: true)
            .AddEnvironmentVariables()
            .Build();
        return configuration.GetConnectionString("Migrations")
            ?? throw new InvalidOperationException(
                "ConnectionStrings:Migrations is not configured. Run infra/scripts/init-env.sh or set ConnectionStrings__Migrations.");
    }
}
