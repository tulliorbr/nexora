using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Nexora.Modules.Notifications.Contracts;
using Nexora.Modules.Notifications.Infrastructure.Email;
using Nexora.TestKit;

namespace Nexora.IntegrationTests;

/// <summary>API factory with an in-memory e-mail sender (no real SMTP in the default suite, NFR-ENV-03).</summary>
internal sealed class TestApiFactory(PostgresFixture postgres) : NexoraApiFactory(postgres)
{
    public FakeEmailSender Emails { get; } = new();

    protected override void ConfigureTestServices(IServiceCollection services)
    {
        services.RemoveAll<IEmailSender>();
        services.AddSingleton<IEmailSender>(Emails);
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
