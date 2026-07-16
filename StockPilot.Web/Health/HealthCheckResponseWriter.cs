using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace StockPilot.Web.Health;

public static class HealthCheckResponseWriter
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static Task WriteAsync(HttpContext context, HealthReport report)
    {
        var isDevelopment = context.RequestServices.GetRequiredService<IHostEnvironment>().IsDevelopment();
        var response = new
        {
            Status = report.Status.ToString(),
            Duration = report.TotalDuration.TotalMilliseconds,
            TimestampUtc = DateTime.UtcNow,
            Checks = report.Entries.Select(entry => CreateEntry(entry, isDevelopment)).ToArray()
        };

        context.Response.ContentType = "application/json; charset=utf-8";
        return context.Response.WriteAsync(JsonSerializer.Serialize(response, JsonOptions));
    }

    private static object CreateEntry(KeyValuePair<string, HealthReportEntry> entry, bool isDevelopment)
    {
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = entry.Key,
            ["Status"] = entry.Value.Status.ToString(),
            ["Duration"] = entry.Value.Duration.TotalMilliseconds
        };

        if (isDevelopment)
        {
            if (!string.IsNullOrWhiteSpace(entry.Value.Description))
            {
                payload["Description"] = entry.Value.Description;
            }

            if (entry.Value.Data.Count > 0)
            {
                payload["Data"] = entry.Value.Data;
            }
        }

        return payload;
    }
}
