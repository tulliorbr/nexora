using Nexora.BuildingBlocks.Outbox;

namespace Nexora.UnitTests.BuildingBlocks;

public sealed class OutboxTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private readonly OutboxRetryPolicy _policy = new();

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 4)]
    [InlineData(3, 16)]
    [InlineData(4, 64)]
    [InlineData(5, 256)]
    [InlineData(6, 600)] // capped at 10 min
    [InlineData(7, 600)]
    public void Backoff_is_exponential_and_capped(int attempts, int expectedSeconds) =>
        _policy.DelayForAttempt(attempts).ShouldBe(TimeSpan.FromSeconds(expectedSeconds));

    [Fact]
    public void Failure_schedules_retry_until_max_attempts_then_dead_letters()
    {
        var message = OutboxMessage.Create(Guid.CreateVersion7(), "email.send", "{}", Now, null, null);

        for (var i = 1; i < _policy.MaxAttempts; i++)
        {
            message.MarkFailed(Now, "boom", _policy);
            message.DeadLetteredAt.ShouldBeNull();
            message.AvailableAt.ShouldBe(Now + _policy.DelayForAttempt(i));
        }

        message.MarkFailed(Now, "boom", _policy);
        message.Attempts.ShouldBe(_policy.MaxAttempts);
        message.DeadLetteredAt.ShouldBe(Now);
    }

    [Fact]
    public void Last_error_is_truncated_to_2000_characters()
    {
        var message = OutboxMessage.Create(Guid.CreateVersion7(), "email.send", "{}", Now, null, null);

        message.MarkFailed(Now, new string('x', 5000), _policy);

        message.LastError!.Length.ShouldBe(OutboxMessage.MaxLastErrorLength);
    }

    [Fact]
    public void Processing_replaces_payload_with_scrubbed_version()
    {
        var message = OutboxMessage.Create(Guid.CreateVersion7(), "email.send", """{"link":"https://x/#token=abc"}""", Now, null, null);

        message.MarkProcessed(Now, """{"link":"[scrubbed]"}""");

        message.ProcessedAt.ShouldBe(Now);
        message.Payload.ShouldNotContain("token=");
    }
}
