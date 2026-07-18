using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StockPilot.Shared.Models;
using StockPilot.Web.Middleware;

namespace StockPilot.Web.Controllers.Api.V1;

[ApiController]
[Produces("application/json")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
public abstract class ApiV1ControllerBase : ControllerBase
{
    protected int CurrentUserId => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) ? userId : 0;

    protected string CurrentUserName => User.FindFirstValue("full_name")
        ?? User.Identity?.Name
        ?? "System";

    protected string CurrentRole => User.FindFirstValue(ClaimTypes.Role) ?? "System";

    protected string CorrelationId => HttpContext.Items.TryGetValue(CorrelationContext.ItemKey, out var value) && value is string text && !string.IsNullOrWhiteSpace(text)
        ? text
        : HttpContext.TraceIdentifier;

    protected IActionResult MapOperationResult(OperationResult result, string successMessage = "Islem tamamlandi.")
    {
        if (result.Succeeded)
        {
            return Ok(new { message = string.IsNullOrWhiteSpace(result.Message) ? successMessage : result.Message });
        }

        var detail = result.Errors.FirstOrDefault() ?? result.Message;
        var statusCode = ResolveStatusCode(detail, result.Message);
        return StatusCode(statusCode, CreateProblemDetails(statusCode, detail, result.Message));
    }

    protected ProblemDetails CreateProblemDetails(int statusCode, string detail, string? title = null)
    {
        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = title ?? GetDefaultTitle(statusCode),
            Detail = detail,
            Instance = HttpContext.Request.Path
        };

        problem.Extensions["correlationId"] = CorrelationId;
        problem.Extensions["traceId"] = HttpContext.TraceIdentifier;
        return problem;
    }

    protected ProblemDetails CreateValidationProblemDetails(Dictionary<string, string[]> errors, string detail = "Validation hatasi olustu.")
    {
        var problem = new ValidationProblemDetails(errors)
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Validation hatasi",
            Detail = detail,
            Instance = HttpContext.Request.Path
        };

        problem.Extensions["correlationId"] = CorrelationId;
        problem.Extensions["traceId"] = HttpContext.TraceIdentifier;
        return problem;
    }

    protected IActionResult NotFoundProblem(string detail = "Kayit bulunamadi.")
    {
        return NotFound(CreateProblemDetails(StatusCodes.Status404NotFound, detail));
    }

    protected IActionResult ConflictProblem(string detail = "Cakisma olustu.")
    {
        return Conflict(CreateProblemDetails(StatusCodes.Status409Conflict, detail));
    }

    protected IActionResult UnauthorizedProblem(string detail = "Kimlik dogrulama basarisiz.")
    {
        return Unauthorized(CreateProblemDetails(StatusCodes.Status401Unauthorized, detail));
    }

    protected IActionResult ForbiddenProblem(string detail = "Yetkiniz yok.")
    {
        return StatusCode(StatusCodes.Status403Forbidden, CreateProblemDetails(StatusCodes.Status403Forbidden, detail));
    }

    private static int ResolveStatusCode(string? detail, string? message)
    {
        var text = $"{detail} {message}".ToLowerInvariant();
        if (text.Contains("bulunamadi") || text.Contains("bulunamadı"))
        {
            return StatusCodes.Status404NotFound;
        }

        if (text.Contains("guncellendi") || text.Contains("güncellendi") || text.Contains("cakis") || text.Contains("conflict"))
        {
            return StatusCodes.Status409Conflict;
        }

        if (text.Contains("yetki") || text.Contains("izin"))
        {
            return StatusCodes.Status403Forbidden;
        }

        return StatusCodes.Status400BadRequest;
    }

    private static string GetDefaultTitle(int statusCode)
    {
        return statusCode switch
        {
            StatusCodes.Status400BadRequest => "Bad Request",
            StatusCodes.Status401Unauthorized => "Unauthorized",
            StatusCodes.Status403Forbidden => "Forbidden",
            StatusCodes.Status404NotFound => "Not Found",
            StatusCodes.Status409Conflict => "Conflict",
            _ => "Request Failed"
        };
    }
}
