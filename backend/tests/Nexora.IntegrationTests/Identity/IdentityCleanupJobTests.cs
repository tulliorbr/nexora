using Microsoft.Extensions.DependencyInjection;
using Nexora.Modules.Identity.Infrastructure;
using Nexora.TestKit;
using static Nexora.IntegrationTests.Identity.IdentityTestHelpers;

namespace Nexora.IntegrationTests.Identity;

/// <summary>AUTH-001.AC-08: pending accounts older than 7 days are purged by the system role job.</summary>
public sealed class IdentityCleanupJobTests(PostgresFixture postgres) : IAsyncLifetime
{
    private readonly TestApiFactory _factory = new(postgres);

    public async ValueTask InitializeAsync() => await postgres.ResetAsync();

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Pending_accounts_older_than_seven_days_are_removed_with_their_tokens()
    {
        using var browser = await _factory.CreateBrowserAsync(Ct);
        await browser.SignupAsync("antigo@exemplo.com");
        _factory.Clock.Advance(TimeSpan.FromDays(1) + TimeSpan.FromMinutes(1));
        await browser.SignupAsync("recente@exemplo.com");
        await CreateVerifiedUserAsync(_factory, postgres, "ativo@exemplo.com");
        _factory.Clock.Advance(TimeSpan.FromDays(6)); // antigo: 7 d + 1 min; recente: 6 d

        var purged = await _factory.Services.GetRequiredService<IdentityCleanupJob>().RunOnceAsync(Ct);

        purged.ShouldBe(1);
        (await ScalarAsync<long>(postgres, "SELECT count(*) FROM identity.users WHERE email_normalized = 'antigo@exemplo.com'")).ShouldBe(0);
        (await ScalarAsync<long>(postgres, "SELECT count(*) FROM identity.users WHERE email_normalized IN ('recente@exemplo.com','ativo@exemplo.com')")).ShouldBe(2);
        (await ScalarAsync<long>(postgres,
            "SELECT count(*) FROM identity.user_tokens t LEFT JOIN identity.users u ON u.id = t.user_id WHERE u.id IS NULL")).ShouldBe(0);
    }
}
