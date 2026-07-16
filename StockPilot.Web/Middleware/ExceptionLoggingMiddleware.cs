using System.Security.Claims;
using System.Diagnostics;

namespace StockPilot.Web.Middleware;

public sealed class ExceptionLoggingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionLoggingMiddleware> _logger;

    public ExceptionLoggingMiddleware(RequestDelegate next, ILogger<ExceptionLoggingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception exception)
        {
            LogException(context, exception);
            context.Items[RequestLogContextKeys.ExceptionLogged] = true;
            throw;
        }
    }

    private void LogException(HttpContext context, Exception exception)
    {
        var correlationId = GetCorrelationId(context);
        var userContext = ResolveUserContext(context);
        var stopwatch = context.Items.TryGetValue(RequestLogContextKeys.StartStopwatch, out var startValue) && startValue is Stopwatch startStopwatch
            ? startStopwatch
            : null;
        var elapsedMilliseconds = stopwatch?.ElapsedMilliseconds ?? 0;
        var statusCode = context.Response?.StatusCode is >= 500
            ? context.Response.StatusCode
            : StatusCodes.Status500InternalServerError;

        _logger.LogError(
            exception,
            "Unhandled exception. Path={Path} Method={Method} StatusCode={StatusCode} ElapsedMilliseconds={ElapsedMilliseconds} UserId={UserId} UserName={UserName} Role={Role} CorrelationId={CorrelationId}",
            context.Request.Path.Value ?? "/",
            context.Request.Method,
            statusCode,
            elapsedMilliseconds,
            userContext.UserId,
            userContext.UserName,
            userContext.Role,
            correlationId);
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

    private static string GetCorrelationId(HttpContext context)
    {
        if (context.Items.TryGetValue(CorrelationContext.ItemKey, out var value) && value is string itemValue && !string.IsNullOrWhiteSpace(itemValue))
        {
            return itemValue;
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
}
