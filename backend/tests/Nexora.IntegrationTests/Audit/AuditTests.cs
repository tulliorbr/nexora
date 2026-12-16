using System.Net;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Nexora.BuildingBlocks.Persistence;
using Nexora.IntegrationTests.Identity;
using Nexora.Modules.Audit.Contracts;
using Nexora.Modules.Audit.Infrastructure;
using Nexora.TestKit;
using Npgsql;
using static Nexora.IntegrationTests.Identity.IdentityTestHelpers;

namespace Nexora.IntegrationTests.Audit;

/// <summary>AUD-001 (recording, grants, RLS, allowlist, transactionality, catalog coverage) and log hygiene.</summary>
public sealed partial class AuditTests(PostgresFixture postgres) : IAsyncLifetime
{
    private readonly TestApiFactory _factory = new(postgres);

    public async ValueTask InitializeAsync() => await postgres.ResetAsync();

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    [Theory] // AUD-001.AC-03
    [InlineData("UPDATE audit.audit_events SET action = 'x.y'")]
    [InlineData("DELETE FROM audit.audit_events")]
    public async Task App_role_cannot_update_or_delete_audit_events(string sql)
    {
        await using var connection = new NpgsqlConnection(postgres.AppConnectionString);
        await connection.OpenAsync(Ct);
        await using var command = new NpgsqlCommand(sql, connection);

        var error = await Should.ThrowAsync<PostgresException>(() => command.ExecuteNonQueryAsync(Ct));

        error.SqlState.ShouldBe(PostgresErrorCodes.InsufficientPrivilege);
    }

    [Fact] // AUD-001.AC-04 / FR-06 (user scope): an event for another subject is rejected by RLS
    public async Task Rls_rejects_user_events_for_a_different_subject()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var audit = scope.ServiceProvider.GetRequiredService<IAuditLog>();
        var me = Guid.CreateVersion7();
        await unitOfWork.SetUserAsync(me, Ct);

        audit.RecordUserEvent(AuditActions.UserLoggedOut, Guid.CreateVersion7(), AuditActor.User(me, "Eu"), null);

        var error = await Should.ThrowAsync<Microsoft.EntityFrameworkCore.DbUpdateException>(() => unitOfWork.CommitAsync(Ct));
        error.InnerException.ShouldBeOfType<PostgresException>().SqlState.ShouldBe("42501"); // row-level security violation
    }

    [Fact] // AUD-001 §8: without app.user_id the insert fails closed
    public async Task Rls_rejects_events_when_no_user_context_is_set()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var subject = Guid.CreateVersion7();

        scope.ServiceProvider.GetRequiredService<IAuditLog>()
            .RecordUserEvent(AuditActions.UserLoggedOut, subject, AuditActor.User(subject, "Eu"), null);

        await Should.ThrowAsync<Microsoft.EntityFrameworkCore.DbUpdateException>(() => unitOfWork.CommitAsync(Ct));
    }

    [Fact] // AUD-001.AC-05
    public async Task Metadata_outside_the_allowlist_throws_in_the_test_environment()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var audit = scope.ServiceProvider.GetRequiredService<IAuditLog>();
        var subject = Guid.CreateVersion7();

        Should.Throw<AuditMetadataException>(() => audit.RecordUserEvent(
            AuditActions.UserLoggedIn, subject, AuditActor.User(subject, "Eu"), null,
            new Dictionary<string, object?> { ["password"] = "nunca" }));
    }

    [Fact] // AUD-001.AC-02 / FR-08
    public async Task Uncommitted_unit_of_work_persists_neither_change_nor_event()
    {
        var subject = Guid.CreateVersion7();
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            await unitOfWork.SetUserAsync(subject, Ct);
            scope.ServiceProvider.GetRequiredService<IAuditLog>()
                .RecordUserEvent(AuditActions.UserLoggedOut, subject, AuditActor.User(subject, "Eu"), null);
            scope.ServiceProvider.GetRequiredService<Nexora.Modules.Notifications.Contracts.IEmailOutbox>()
                .Enqueue(new Nexora.Modules.Notifications.Contracts.PasswordChangedEmail("x@exemplo.com", "X"));
            // Simulated failure: the scope ends before CommitAsync.
        }

        (await ScalarAsync<long>(postgres, "SELECT count(*) FROM audit.audit_events")).ShouldBe(0);
        (await ScalarAsync<long>(postgres, "SELECT count(*) FROM infra.outbox_messages")).ShouldBe(0);
    }

    [Fact] // AUD-001.AC-07 (catalog coverage), AC-06 (no secrets in events), AC-09 (user scope), AUTH-007.AC-09 (logs)
    public async Task Every_cataloged_action_is_produced_by_the_identity_flows_without_leaking_secrets()
    {
        // signed_up, email_verified
        await CreateVerifiedUserAsync(_factory, postgres, "ana@exemplo.com");
        using var browser = await _factory.CreateBrowserAsync(Ct);
        // login_failed ×10 → locked_out
        for (var i = 0; i < 10; i++)
        {
            await browser.LoginAsync("ana@exemplo.com", "senha errada mas longa");
            _factory.Clock.Advance(TimeSpan.FromSeconds(13));
        }

        _factory.Clock.Advance(TimeSpan.FromMinutes(16));
        // logged_in, password_changed (+ session_revoked via the session limit below), logged_out
        (await browser.LoginAsync("ana@exemplo.com")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await browser.PostJsonAsync("/api/v1/auth/password/change",
            new { currentPassword = StrongPassword, newPassword = OtherStrongPassword })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        for (var i = 0; i < 20; i++)
        {
            using var extra = await _factory.CreateBrowserAsync(Ct);
            await extra.LoginAsync("ana@exemplo.com", OtherStrongPassword);
        }

        (await browser.PostJsonAsync("/api/v1/auth/logout")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        // password_reset
        await browser.PostJsonAsync("/api/v1/auth/password/forgot", new { email = "ana@exemplo.com" });
        var token = await LatestTokenAsync(postgres, "ana@exemplo.com", "password-reset");
        (await browser.PostJsonAsync("/api/v1/auth/password/reset", new { token, newPassword = "terceira senha bem longa" }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var recorded = await ActionsAsync();
        foreach (var action in AuditActions.All)
        {
            recorded.ShouldContain(action.Name, $"no integration flow produced '{action.Name}' (AUD-001.AC-07)");
        }

        (await ScalarAsync<long>(postgres,
            "SELECT count(*) FROM audit.audit_events WHERE scope <> 'user' OR organization_id IS NOT NULL OR subject_user_id IS NULL")).ShouldBe(0);
        var metadata = await ScalarAsync<string>(postgres, "SELECT string_agg(metadata::text, ' ') FROM audit.audit_events");
        metadata.ShouldNotBeNull();
        metadata.ShouldNotContain(StrongPassword);
        metadata.ShouldNotContain(OtherStrongPassword);
        metadata.ShouldNotContain("ana@exemplo.com");
        LongBase64UrlValue().IsMatch(metadata).ShouldBeFalse("a token-like value was found in audit metadata");

        var logs = string.Join('\n', _factory.Logs.Lines);
        logs.ShouldNotContain(StrongPassword);
        logs.ShouldNotContain(OtherStrongPassword);
        logs.ShouldNotContain(token);
    }

    private async Task<List<string>> ActionsAsync()
    {
        await using var connection = new NpgsqlConnection(postgres.OwnerConnectionString);
        await connection.OpenAsync(Ct);
        await using var command = new NpgsqlCommand("SELECT DISTINCT action FROM audit.audit_events", connection);
        var actions = new List<string>();
        await using var reader = await command.ExecuteReaderAsync(Ct);
        while (await reader.ReadAsync(Ct))
        {
            actions.Add(reader.GetString(0));
        }

        return actions;
    }

    [GeneratedRegex("\"[A-Za-z0-9_-]{32,}\"")]
    private static partial Regex LongBase64UrlValue();
}
