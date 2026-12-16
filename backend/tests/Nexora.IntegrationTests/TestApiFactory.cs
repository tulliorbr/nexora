using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Nexora.Modules.Notifications.Contracts;
using Nexora.Modules.Notifications.Infrastructure.Email;
using Nexora.TestKit;

namespace Nexora.IntegrationTests;

/// <summary>API factory with an in-memory e-mail sender (no real SMTP in the default suite, NFR-ENV-03).</summary>
internal sealed class TestApiFactory(PostgresFixture postgres) : NexoraApiFactory(postgres)
{
    public FakeEmailSender Emails { get; } = new();

    public CapturingLoggerProvider Logs { get; } = new();

    protected override void ConfigureTestServices(IServiceCollection services)
    {
        services.RemoveAll<IEmailSender>();
        services.AddSingleton<IEmailSender>(Emails);
        services.AddSingleton<ILoggerProvider>(Logs);
    }
}

/// <summary>Captures every log line (message + exception) to check log hygiene (NFR-OBS-04, AUTH-007.AC-09).</summary>
internal sealed class CapturingLoggerProvider : ILoggerProvider
{
    private readonly System.Collections.Concurrent.ConcurrentQueue<string> _lines = new();

    public IReadOnlyCollection<string> Lines => _lines;

    public ILogger CreateLogger(string categoryName) => new Logger(this);

    public void Dispose()
    {
    }

    private sealed class Logger(CapturingLoggerProvider provider) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            provider._lines.Enqueue($"{formatter(state, exception)} {exception}");
    }
}

internal sealed class FakeEmailSender : IEmailSender
{
    private readonly List<EmailMessage> _sent = [];

    public IReadOnlyList<EmailMessage> Sent => _sent;

    public int FailuresToSimulate { get; set; }

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        if (FailuresToSimulate > 0)
        {
            FailuresToSimulate--;
            throw new InvalidOperationException("SMTP unavailable (simulated)");
        }

        _sent.Add(message);
        return Task.CompletedTask;
    }
}
