using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace StockPilot.Web.Controllers;

[AllowAnonymous]
[Route("dev")]
public class DiagnosticsController : Controller
{
    private readonly IWebHostEnvironment _environment;

    public DiagnosticsController(IWebHostEnvironment environment)
    {
        _environment = environment;
    }

    [HttpGet("throw")]
    public IActionResult Throw()
    {
        if (!_environment.IsDevelopment())
        {
            return NotFound();
        }

        throw new InvalidOperationException("Development diagnostics exception.");
    }
}
