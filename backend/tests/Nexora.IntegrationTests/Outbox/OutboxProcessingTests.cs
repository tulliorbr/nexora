using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Nexora.BuildingBlocks.Outbox;
using Nexora.BuildingBlocks.Persistence;
using Nexora.Modules.Notifications.Contracts;
using Nexora.TestKit;

namespace Nexora.IntegrationTests.Outbox;

/// <summary>ADR-007 / NFR-AVL-02/03: enqueue as nexora_app, process as nexora_system, retry, dead-letter, scrub.</summary>
public sealed class OutboxProcessingTests(PostgresFixture postgres) : IAsyncLifetime
{
    private readonly TestApiFactory _factory = new(postgres);

    public async ValueTask InitializeAsync()
    {
        await postgres.ResetAsync();
        _ = _factory.Server; // build host
    }

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Enqueued_email_is_sent_once_and_payload_is_scrubbed()
    {
        await EnqueueAsync(new EmailMessage("ana@exemplo.com", "Verifique seu e-mail", "https://localhost/verify-email#token=s3cr3t"));

        (await ProcessAsync()).ShouldBe(1);
        (await ProcessAsync()).ShouldBe(0);

        _factory.Emails.Sent.ShouldHaveSingleItem().Subject.ShouldBe("Verifique seu e-mail");
        var stored = await SingleMessageAsync();
        stored.ProcessedAt.ShouldNotBeNull();
        stored.Payload.ShouldNotContain("s3cr3t");
    }

    [Fact]
    public async Task Failed_delivery_is_retried_after_backoff()
    {
        _factory.Emails.FailuresToSimulate = 1;
        await EnqueueAsync(new EmailMessage("ana@exemplo.com", "Assunto", "Corpo"));

        await ProcessAsync();
        var failed = await SingleMessageAsync();
        failed.Attempts.ShouldBe(1);
        failed.ProcessedAt.ShouldBeNull();
        failed.LastError.ShouldNotBeNull().ShouldContain("SMTP unavailable");

        (await ProcessAsync()).ShouldBe(0, "message is not available before the backoff delay");

        _factory.Clock.Advance(TimeSpan.FromSeconds(1));
        (await ProcessAsync()).ShouldBe(1);
        _factory.Emails.Sent.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Message_is_dead_lettered_after_max_attempts()
    {
        var policy = new OutboxRetryPolicy();
        _factory.Emails.FailuresToSimulate = policy.MaxAttempts;
        await EnqueueAsync(new EmailMessage("ana@exemplo.com", "Assunto", "Corpo"));

        for (var attempt = 1; attempt <= policy.MaxAttempts; attempt++)
        {
            (await ProcessAsync()).ShouldBe(1);
            _factory.Clock.Advance(policy.MaxDelay);
        }

        var message = await SingleMessageAsync();
        message.DeadLetteredAt.ShouldNotBeNull();
        message.Attempts.ShouldBe(policy.MaxAttempts);
        (await ProcessAsync()).ShouldBe(0);
    }

    private async Task EnqueueAsync(EmailMessage email)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<IOutbox>().Enqueue(NotificationMessageTypes.Email, email);
        await scope.ServiceProvider.GetRequiredService<InfraDbContext>().SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private Task<int> ProcessAsync() =>
        _factory.Services.GetRequiredService<OutboxProcessor>().ProcessBatchAsync(TestContext.Current.CancellationToken);

    private async Task<OutboxMessage> SingleMessageAsync()
    {
        await using var db = _factory.Services.GetRequiredService<SystemDbContextFactory>().CreateInfra();
        return await db.OutboxMessages.AsNoTracking().SingleAsync(TestContext.Current.CancellationToken);
    }
}
