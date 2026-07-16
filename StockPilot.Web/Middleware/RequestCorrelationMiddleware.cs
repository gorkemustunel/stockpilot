using Microsoft.AspNetCore.Http;

namespace StockPilot.Web.Middleware;

public static class CorrelationContext
{
    public const string ItemKey = "StockPilot.CorrelationId";
    public const string HeaderName = "X-Correlation-ID";
}

public sealed class RequestCorrelationMiddleware
{
    private readonly RequestDelegate _next;

    public RequestCorrelationMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = ResolveCorrelationId(context);
        context.Items[CorrelationContext.ItemKey] = correlationId;

        context.Response.OnStarting(() =>
        {
            if (!context.Response.Headers.ContainsKey(CorrelationContext.HeaderName))
            {
                context.Response.Headers[CorrelationContext.HeaderName] = correlationId;
            }

            return Task.CompletedTask;
        });

        await _next(context);
    }

    private static string ResolveCorrelationId(HttpContext context)
    {
        if (context.Request.Headers.TryGetValue(CorrelationContext.HeaderName, out var headerValue))
        {
            var incomingCorrelationId = headerValue.ToString().Trim();
            if (!string.IsNullOrWhiteSpace(incomingCorrelationId))
            {
                return incomingCorrelationId;
            }
        }

        if (!string.IsNullOrWhiteSpace(context.TraceIdentifier))
        {
            return context.TraceIdentifier;
        }

        return Guid.NewGuid().ToString("N");
    }
}
