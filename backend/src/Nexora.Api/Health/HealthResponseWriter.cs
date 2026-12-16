using System.Text.Json;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Nexora.Api.Health;

/// <summary>Minimal JSON health response without exception details (no internal data leaks).</summary>
internal static class HealthResponseWriter
{
    public static Task WriteAsync(HttpContext context, HealthReport report)
    {
        context.Response.ContentType = "application/json";
        var body = new
        {
            status = report.Status.ToString(),
            checks = report.Entries.ToDictionary(e => e.Key, e => e.Value.Status.ToString()),
        };
        return context.Response.WriteAsync(JsonSerializer.Serialize(body, JsonSerializerOptions.Web));
    }
}
