using System.Net;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;

namespace Nexora.TestKit;

/// <summary>
/// Behaves like the SPA in a browser: HTTPS, a cookie jar, and the <c>X-XSRF-TOKEN</c> header copied from the
/// <c>XSRF-TOKEN</c> cookie on unsafe methods (AUTH README §2.4). Session tokens stay in cookies only.
/// </summary>
public sealed class BrowserSession : IDisposable
{
    public static readonly Uri Origin = new("https://localhost");

    internal BrowserSession(NexoraApiFactory factory)
    {
        Cookies = new CookieContainer();
        Http = factory.CreateDefaultClient(Origin, new CsrfHeaderHandler(this), new CookieContainerHandler(Cookies));
    }

    public HttpClient Http { get; }

    public CookieContainer Cookies { get; }

    /// <summary>When false, requests are sent without the antiforgery header (to test CSRF rejection).</summary>
    public bool SendCsrfHeader { get; set; } = true;

    public string? Cookie(string name, string path = "/") => Cookies.GetCookies(new Uri(Origin, path))[name]?.Value;

    public async Task InitializeCsrfAsync(CancellationToken cancellationToken = default)
    {
        using var response = await Http.GetAsync(new Uri("/api/v1/auth/csrf", UriKind.Relative), cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    public void Dispose() => Http.Dispose();

    private sealed class CsrfHeaderHandler(BrowserSession session) : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var safe = request.Method == HttpMethod.Get || request.Method == HttpMethod.Head || request.Method == HttpMethod.Options;
            if (!safe && session.SendCsrfHeader && session.Cookie("XSRF-TOKEN") is { } token)
            {
                request.Headers.Remove("X-XSRF-TOKEN");
                request.Headers.Add("X-XSRF-TOKEN", token);
            }

            return base.SendAsync(request, cancellationToken);
        }
    }
}
