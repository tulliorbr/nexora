using Microsoft.AspNetCore.Http;

namespace Nexora.Modules.Identity.Infrastructure;

/// <summary>Session cookies of AUTH README §2.1. Tokens never reach JavaScript (NFR-SEC-03).</summary>
internal static class AuthCookies
{
    public const string AccessToken = "__Host-nx_at";
    public const string RefreshToken = "__Secure-nx_rt";
    public const string RefreshPath = "/api/v1/auth";

    public static void Write(HttpResponse response, string accessToken, TimeSpan accessLifetime, string refreshToken, TimeSpan refreshLifetime)
    {
        ArgumentNullException.ThrowIfNull(response);
        response.Cookies.Append(AccessToken, accessToken, Options("/", accessLifetime));
        response.Cookies.Append(RefreshToken, refreshToken, Options(RefreshPath, refreshLifetime));
    }

    public static void Clear(HttpResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        response.Cookies.Delete(AccessToken, Options("/", TimeSpan.Zero));
        response.Cookies.Delete(RefreshToken, Options(RefreshPath, TimeSpan.Zero));
    }

    private static CookieOptions Options(string path, TimeSpan maxAge) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = path,
        MaxAge = maxAge,
        IsEssential = true,
    };
}
