using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Nexora.TestKit;
using Npgsql;

namespace Nexora.IntegrationTests.Identity;

/// <summary>Shared steps for identity tests: API calls as the SPA would make them, and database/outbox inspection.</summary>
internal static partial class IdentityTestHelpers
{
    public const string StrongPassword = "correct horse battery staple";
    public const string OtherStrongPassword = "uma frase longa e segura 42";

    public static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static Task<HttpResponseMessage> PostJsonAsync(this BrowserSession browser, string path, object? body = null) =>
        browser.Http.PostAsJsonAsync(path, body ?? new { }, Ct);

    public static Task<HttpResponseMessage> SignupAsync(this BrowserSession browser, string email, string password = StrongPassword, string name = "Ana Souza") =>
        browser.PostJsonAsync("/api/v1/auth/signup", new { displayName = name, email, password, acceptTerms = true, termsVersion = "2026-12" });

    public static Task<HttpResponseMessage> LoginAsync(this BrowserSession browser, string email, string password = StrongPassword) =>
        browser.PostJsonAsync("/api/v1/auth/login", new { email, password });

    public static async Task<JsonElement> ProblemAsync(this HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>(Ct);

    public static async Task<string?> CodeAsync(this HttpResponseMessage response) =>
        (await response.ProblemAsync()).TryGetProperty("code", out var code) ? code.GetString() : null;

    /// <summary>Signs up, follows the verification link from the outbox and returns the verified account's e-mail.</summary>
    public static async Task<string> CreateVerifiedUserAsync(TestApiFactory factory, PostgresFixture postgres, string email, string password = StrongPassword)
    {
        using var browser = await factory.CreateBrowserAsync(Ct);
        (await browser.SignupAsync(email, password)).EnsureSuccessStatusCode();
        var token = await LatestTokenAsync(postgres, email, "verify-email");
        (await browser.PostJsonAsync("/api/v1/auth/email/verify", new { token })).EnsureSuccessStatusCode();
        return email;
    }

    /// <summary>Extracts the token of the latest e-mail with the given template sent to <paramref name="to"/>.</summary>
    public static async Task<string> LatestTokenAsync(PostgresFixture postgres, string to, string template)
    {
        var bodies = await EmailBodiesAsync(postgres, to, template);
        bodies.ShouldNotBeEmpty($"no '{template}' e-mail to {to} in the outbox");
        return TokenPattern().Match(bodies[^1]).Groups[1].Value;
    }

    public static async Task<List<string>> EmailBodiesAsync(PostgresFixture postgres, string to, string? template = null)
    {
        await using var connection = await OpenAsync(postgres);
        await using var command = new NpgsqlCommand(
            "SELECT payload->>'textBody' FROM infra.outbox_messages WHERE payload->>'to' = $1 AND ($2::text IS NULL OR payload->>'template' = $2) ORDER BY created_at, id",
            connection);
        command.Parameters.AddWithValue(to);
        command.Parameters.Add(new NpgsqlParameter { Value = (object?)template ?? DBNull.Value, NpgsqlDbType = NpgsqlTypes.NpgsqlDbType.Text });
        var result = new List<string>();
        await using var reader = await command.ExecuteReaderAsync(Ct);
        while (await reader.ReadAsync(Ct))
        {
            result.Add(reader.GetString(0));
        }

        return result;
    }

    public static async Task<T?> ScalarAsync<T>(PostgresFixture postgres, string sql, params object[] parameters)
    {
        await using var connection = await OpenAsync(postgres);
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var parameter in parameters)
        {
            command.Parameters.AddWithValue(parameter);
        }

        var value = await command.ExecuteScalarAsync(Ct);
        return value is null or DBNull ? default : (T)value;
    }

    public static async Task<int> ExecuteAsync(PostgresFixture postgres, string sql, params object[] parameters)
    {
        await using var connection = await OpenAsync(postgres);
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var parameter in parameters)
        {
            command.Parameters.AddWithValue(parameter);
        }

        return await command.ExecuteNonQueryAsync(Ct);
    }

    public static async Task<long> AuditCountAsync(PostgresFixture postgres, string action, string email) =>
        await ScalarAsync<long>(postgres,
            "SELECT count(*) FROM audit.audit_events e JOIN identity.users u ON u.id = e.subject_user_id WHERE e.action = $1 AND u.email_normalized = $2",
            action, email.ToLowerInvariant());

    public static IEnumerable<string> SetCookieHeaders(this HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var values) ? values : [];

    private static async Task<NpgsqlConnection> OpenAsync(PostgresFixture postgres)
    {
        // Inspection runs as the owner role, which has explicit owner_all policies (DATA-000 §4.1).
        var connection = new NpgsqlConnection(postgres.OwnerConnectionString);
        await connection.OpenAsync(Ct);
        return connection;
    }

    [GeneratedRegex(@"#token=([A-Za-z0-9_\-]+)")]
    private static partial Regex TokenPattern();
}
