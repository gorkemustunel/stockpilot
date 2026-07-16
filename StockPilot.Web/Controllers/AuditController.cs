using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StockPilot.Application.Audits.Dtos;
using StockPilot.Application.Audits.Services;
using StockPilot.Web.Models.Audit;

namespace StockPilot.Web.Controllers;

[Authorize(Policy = "RequireAdmin")]
public class AuditController : Controller
{
    private readonly IAuditService _auditService;

    public AuditController(IAuditService auditService)
    {
        _auditService = auditService;
    }

    public async Task<IActionResult> Index([FromQuery] AuditLogFilterDto filter, CancellationToken cancellationToken)
    {
        var model = new AuditIndexViewModel
        {
            Filter = filter,
            Logs = await _auditService.GetPagedAsync(filter, cancellationToken)
        };

        return View(model);
    }

    public async Task<IActionResult> Detail(int id, CancellationToken cancellationToken)
    {
        var model = await _auditService.GetDetailAsync(id, cancellationToken);
        return model is null ? NotFound() : View(model);
    }

    [HttpGet]
    public async Task<FileResult> ExportExcel([FromQuery] AuditLogFilterDto filter, CancellationToken cancellationToken)
    {
        var bytes = await _auditService.ExportExcelAsync(filter, cancellationToken);
        return File(bytes,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"StockPilot_Audit_{DateTime.UtcNow:yyyyMMdd_HHmm}.xlsx");
    }

    [HttpGet]
    public async Task<FileResult> ExportCsv([FromQuery] AuditLogFilterDto filter, CancellationToken cancellationToken)
    {
        var bytes = await _auditService.ExportCsvAsync(filter, cancellationToken);
        return File(bytes, "text/csv", $"StockPilot_Audit_{DateTime.UtcNow:yyyyMMdd_HHmm}.csv");
    }
}
