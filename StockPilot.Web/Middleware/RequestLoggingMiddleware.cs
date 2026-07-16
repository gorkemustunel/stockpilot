using System.Diagnostics;
using System.Security.Claims;
using Serilog.Context;

namespace StockPilot.Web.Middleware;

public static class RequestLogContextKeys
{
    public const string StartStopwatch = "StockPilot.RequestStopwatch";
    public const string ExceptionLogged = "StockPilot.ExceptionLogged";
}

public sealed class RequestLoggingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<RequestLoggingMiddleware> _logger;

    public RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var stopwatch = Stopwatch.StartNew();
        context.Items[RequestLogContextKeys.StartStopwatch] = stopwatch;

        var correlationId = ResolveCorrelationId(context);
        var userContext = ResolveUserContext(context);
        var requestPath = context.Request.Path.Value ?? "/";
        var requestMethod = context.Request.Method;

        using (LogContext.PushProperty("CorrelationId", correlationId))
        using (LogContext.PushProperty("UserId", userContext.UserId))
        using (LogContext.PushProperty("UserName", userContext.UserName))
        using (LogContext.PushProperty("Role", userContext.Role))
        using (LogContext.PushProperty("RequestPath", requestPath))
        using (LogContext.PushProperty("RequestMethod", requestMethod))
        {
            try
            {
                await _next(context);
            }
            finally
            {
                stopwatch.Stop();
                var statusCode = context.Response?.StatusCode ?? StatusCodes.Status200OK;
                var elapsedMilliseconds = stopwatch.ElapsedMilliseconds;
                var exceptionLogged = context.Items.ContainsKey(RequestLogContextKeys.ExceptionLogged);
                var requestUserContext = ResolveUserContext(context);

                if (!(exceptionLogged && statusCode >= StatusCodes.Status500InternalServerError))
                {
                    using (LogContext.PushProperty("UserId", requestUserContext.UserId))
                    using (LogContext.PushProperty("UserName", requestUserContext.UserName))
                    using (LogContext.PushProperty("Role", requestUserContext.Role))
                    {
                        var logLevel = statusCode >= StatusCodes.Status500InternalServerError
                            ? LogLevel.Error
                            : statusCode >= StatusCodes.Status400BadRequest
                                ? LogLevel.Warning
                                : LogLevel.Information;

                        _logger.Log(
                            logLevel,
                            "HTTP {RequestMethod} {RequestPath} responded {StatusCode} in {ElapsedMilliseconds} ms",
                            requestMethod,
                            requestPath,
                            statusCode,
                            elapsedMilliseconds);
                    }
                }
            }
        }
    }

    private static string ResolveCorrelationId(HttpContext context)
    {
        if (context.Items.TryGetValue(CorrelationContext.ItemKey, out var itemValue) && itemValue is string correlationId && !string.IsNullOrWhiteSpace(correlationId))
        {
            return correlationId;
        }

        if (context.Request.Headers.TryGetValue(CorrelationContext.HeaderName, out var headerValue))
        {
            var incomingCorrelationId = headerValue.ToString().Trim();
            if (!string.IsNullOrWhiteSpace(incomingCorrelationId))
            {
                return incomingCorrelationId;
            }
        }

        return !string.IsNullOrWhiteSpace(context.TraceIdentifier) ? context.TraceIdentifier : Guid.NewGuid().ToString("N");
    }

    private static (string UserId, string UserName, string Role) ResolveUserContext(HttpContext context)
    {
        if (context.User?.Identity?.IsAuthenticated != true)
        {
            return ("Anonymous", "Anonymous", "Anonymous");
        }

        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "Unknown";
        var userName = context.User.Identity?.Name ?? "AuthenticatedUser";
        var roles = context.User.Claims
            .Where(claim => claim.Type == ClaimTypes.Role)
            .Select(claim => claim.Value)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var role = roles.Length == 0 ? "Unknown" : string.Join(", ", roles);
        return (userId, userName, role);
    }
}
