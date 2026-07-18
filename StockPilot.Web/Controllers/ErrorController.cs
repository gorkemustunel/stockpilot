using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StockPilot.Web.Models;
using StockPilot.Web.Middleware;

namespace StockPilot.Web.Controllers;

[AllowAnonymous]
[Route("Error")]
public class ErrorController : Controller
{
    private readonly IWebHostEnvironment _environment;

    public ErrorController(IWebHostEnvironment environment)
    {
        _environment = environment;
    }

    [HttpGet("{statusCode:int?}")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Index(int statusCode = 500)
    {
        var model = BuildModel(statusCode);

        if (WantsJson())
        {
            return StatusCode(statusCode, BuildProblemDetails(model));
        }

        Response.StatusCode = statusCode;
        var viewName = statusCode == StatusCodes.Status404NotFound ? "NotFound" : "ServerError";
        return View(viewName, model);
    }

    private ErrorViewModel BuildModel(int statusCode)
    {
        var exceptionFeature = HttpContext.Features.Get<IExceptionHandlerPathFeature>();
        var reExecuteFeature = HttpContext.Features.Get<IStatusCodeReExecuteFeature>();
        var exception = exceptionFeature?.Error;
        var correlationId = GetCorrelationId();
        var requestPath = ResolveRequestPath(exceptionFeature, reExecuteFeature);

        return new ErrorViewModel
        {
            StatusCode = statusCode,
            Title = GetTitle(statusCode),
            Message = GetFriendlyMessage(statusCode, exception),
            RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier,
            CorrelationId = correlationId,
            RequestPath = requestPath,
            IsDevelopment = _environment.IsDevelopment(),
            TechnicalDetails = _environment.IsDevelopment() && exception is not null
                ? exception.ToString()
                : null
        };
    }

    private ProblemDetails BuildProblemDetails(ErrorViewModel model)
    {
        var problemDetails = new ProblemDetails
        {
            Status = model.StatusCode,
            Title = model.Title,
            Detail = model.Message,
            Instance = model.RequestPath,
            Type = model.StatusCode == StatusCodes.Status404NotFound
                ? "https://httpstatuses.com/404"
                : "https://httpstatuses.com/500"
        };

        problemDetails.Extensions["correlationId"] = model.CorrelationId;
        problemDetails.Extensions["requestId"] = model.RequestId;

        if (model.IsDevelopment && !string.IsNullOrWhiteSpace(model.TechnicalDetails))
        {
            problemDetails.Extensions["detail"] = model.TechnicalDetails;
        }

        return problemDetails;
    }

    private string ResolveRequestPath(
        IExceptionHandlerPathFeature? exceptionFeature,
        IStatusCodeReExecuteFeature? reExecuteFeature)
    {
        if (reExecuteFeature is not null)
        {
            return $"{reExecuteFeature.OriginalPathBase}{reExecuteFeature.OriginalPath}{reExecuteFeature.OriginalQueryString}";
        }

        if (exceptionFeature is not null && !string.IsNullOrWhiteSpace(exceptionFeature.Path))
        {
            return exceptionFeature.Path;
        }

        return HttpContext.Request.Path.Value ?? "/";
    }

    private string GetTitle(int statusCode)
    {
        return statusCode switch
        {
            StatusCodes.Status404NotFound => "Sayfa bulunamadı",
            StatusCodes.Status500InternalServerError => "Beklenmeyen bir hata oluştu",
            _ => "Bir sorun oluştu"
        };
    }

    private string GetFriendlyMessage(int statusCode, Exception? exception)
    {
        if (exception is not null)
        {
            return exception switch
            {
                DbUpdateConcurrencyException => "Kayıt başka bir kullanıcı tarafından güncellenmiş olabilir. Lütfen sayfayı yenileyip tekrar deneyin.",
                DbUpdateException => "İşlem veritabanına kaydedilemedi. Lütfen tekrar deneyin.",
                InvalidOperationException => "İşlem geçerli durumda tamamlanamadı. Lütfen tekrar deneyin.",
                _ => "Beklenmeyen bir hata oluştu. İşlem tamamlanamadı."
            };
        }

        return statusCode switch
        {
            StatusCodes.Status404NotFound => "Aradığınız sayfa taşınmış, silinmiş veya hiç var olmamış olabilir.",
            StatusCodes.Status500InternalServerError => "Sunucu tarafında beklenmeyen bir sorun oluştu.",
            _ => "İşlem sırasında bir hata oluştu."
        };
    }

    private bool WantsJson()
    {
        if (Request.Path.StartsWithSegments("/api"))
        {
            return true;
        }

        if (Request.Headers.TryGetValue("X-Requested-With", out var requestedWith) &&
            string.Equals(requestedWith.ToString(), "XMLHttpRequest", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var accept = Request.Headers.Accept.ToString();
        return accept.Contains("application/json", StringComparison.OrdinalIgnoreCase) ||
               accept.Contains("application/problem+json", StringComparison.OrdinalIgnoreCase);
    }

    private string GetCorrelationId()
    {
        if (HttpContext.Items.TryGetValue(CorrelationContext.ItemKey, out var value) && value is string itemValue && !string.IsNullOrWhiteSpace(itemValue))
        {
            return itemValue;
        }

        if (Request.Headers.TryGetValue(CorrelationContext.HeaderName, out var headerValue))
        {
            var incomingCorrelationId = headerValue.ToString().Trim();
            if (!string.IsNullOrWhiteSpace(incomingCorrelationId))
            {
                return incomingCorrelationId;
            }
        }

        return !string.IsNullOrWhiteSpace(HttpContext.TraceIdentifier) ? HttpContext.TraceIdentifier : Guid.NewGuid().ToString("N");
    }
}
