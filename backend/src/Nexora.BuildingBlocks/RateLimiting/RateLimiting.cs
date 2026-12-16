using System.Collections.Concurrent;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Nexora.BuildingBlocks.Http;
using Nexora.BuildingBlocks.Results;
using Nexora.BuildingBlocks.Telemetry;

namespace Nexora.BuildingBlocks.RateLimiting;

/// <summary>Named policies of AUTH-007 §5. Values come from configuration (<c>RateLimiting:Policies</c>).</summary>
public static class RateLimitPolicies
{
    public const string LoginIp = "auth-login-ip";
    public const string LoginAccount = "auth-login-account";
    public const string Signup = "auth-signup";
    public const string EmailTarget = "auth-email-target";
    public const string EmailIp = "auth-email-ip";
    public const string TokenIp = "auth-token-ip";
    public const string Refresh = "auth-refresh";
    public const string Authenticated = "api-authenticated";

    /// <summary>Policies partitioned by client IP and applied by the ASP.NET Core rate limiting middleware.</summary>
    internal static readonly string[] IpPolicies = [LoginIp, Signup, EmailIp, TokenIp];
}

public sealed class RateLimitPolicyOptions
{
    [Range(1, int.MaxValue)]
    public int PermitLimit { get; set; }

    [Range(1, int.MaxValue)]
    public int WindowSeconds { get; set; }
}

public sealed class RateLimitingOptions
{
    public const string SectionName = "RateLimiting";

    public Dictionary<string, RateLimitPolicyOptions> Policies { get; init; } = [];

    internal RateLimitPolicyOptions Get(string policy) =>
        Policies.TryGetValue(policy, out var options)
            ? options
            : throw new InvalidOperationException($"Rate limit policy '{policy}' is not configured.");
}

/// <summary>
/// Rate limits keyed by values only known inside the handler (normalized e-mail), e.g. <c>auth-login-account</c> and
/// <c>auth-email-target</c>. Uses the same limiter and configuration as the middleware policies.
/// </summary>
public interface IRateLimitGate
{
    /// <summary>Consumes one permit; returns <c>null</c> when allowed, or the retry-after delay when limited.</summary>
    TimeSpan? TryAcquire(string policy, string key);
}

internal sealed class RateLimitGate(IOptions<RateLimitingOptions> options, TimeProvider clock) : IRateLimitGate, IDisposable
{
    private readonly ConcurrentDictionary<string, PartitionedRateLimiter<string>> _limiters = new();

    public TimeSpan? TryAcquire(string policy, string key)
    {
        var limiter = _limiters.GetOrAdd(policy, p =>
        {
            var config = options.Value.Get(p);
            return PartitionedRateLimiter.Create<string, string>(k => RateLimitPartition.Get(k, _ =>
                new SlidingWindowLogLimiter(config.PermitLimit, TimeSpan.FromSeconds(config.WindowSeconds), clock)));
        });
        using var lease = limiter.AttemptAcquire(key);
        if (lease.IsAcquired)
        {
            return null;
        }

        NexoraTelemetry.RateLimited.Add(1, new KeyValuePair<string, object?>("policy", policy));
        return lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter) ? retryAfter : TimeSpan.FromSeconds(1);
    }

    public void Dispose()
    {
        foreach (var limiter in _limiters.Values)
        {
            limiter.Dispose();
        }
    }
}

public static class RateLimitingRegistration
{
    public static IServiceCollection AddNexoraRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<RateLimitingOptions>()
            .Bind(configuration.GetSection(RateLimitingOptions.SectionName))
            .Validate(o => o.Policies.Values.All(p => p.PermitLimit > 0 && p.WindowSeconds > 0), "Invalid rate limit policy")
            .ValidateOnStart();
        services.AddSingleton<IRateLimitGate, RateLimitGate>();

        services.AddRateLimiter(o =>
        {
            o.OnRejected = async (context, cancellationToken) =>
            {
                var policy = context.HttpContext.GetEndpoint()?.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName ?? "unknown";
                NexoraTelemetry.RateLimited.Add(1, new KeyValuePair<string, object?>("policy", policy));
                var retryAfter = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var value) ? value : TimeSpan.FromSeconds(1);
                await WriteTooManyRequestsAsync(context.HttpContext, retryAfter);
            };

            foreach (var policy in RateLimitPolicies.IpPolicies)
            {
                o.AddPolicy(policy, context => Partition(context, policy, ClientIp(context)));
            }

            o.AddPolicy(RateLimitPolicies.Authenticated, context =>
                Partition(context, RateLimitPolicies.Authenticated, context.User.FindFirst("sub")?.Value ?? ClientIp(context)));
        });
        return services;
    }

    /// <summary>Writes the uniform 429 problem with <c>Retry-After</c> (AUTH-007 §10).</summary>
    public static Task WriteTooManyRequestsAsync(HttpContext context, TimeSpan retryAfter)
    {
        ArgumentNullException.ThrowIfNull(context);
        var seconds = (int)Math.Ceiling(retryAfter.TotalSeconds);
        context.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
        return TooManyRequests(seconds).ToProblem().ExecuteAsync(context);
    }

    public static Error TooManyRequests(int seconds) =>
        new("rate_limited", $"Muitas tentativas. Tente novamente em {seconds} segundos.", ErrorKind.TooManyRequests);

    /// <summary>Client IP after <c>ForwardedHeaders</c> (only known proxies are trusted, AUTH-007.FR-05).</summary>
    public static string ClientIp(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    }

    private static RateLimitPartition<string> Partition(HttpContext context, string policy, string key)
    {
        var options = context.RequestServices.GetRequiredService<IOptions<RateLimitingOptions>>().Value.Get(policy);
        var clock = context.RequestServices.GetRequiredService<TimeProvider>();
        return RateLimitPartition.Get(key, _ =>
            new SlidingWindowLogLimiter(options.PermitLimit, TimeSpan.FromSeconds(options.WindowSeconds), clock));
    }
}
