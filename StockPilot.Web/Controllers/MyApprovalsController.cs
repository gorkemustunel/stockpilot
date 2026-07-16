using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using StockPilot.Application.Workflows.Dtos;
using StockPilot.Application.Workflows.Services;
using StockPilot.Domain.Enums;
using StockPilot.Shared.Constants;
using StockPilot.Shared.Models;
using StockPilot.Web.Models.Workflows;

namespace StockPilot.Web.Controllers;

[Authorize]
public class MyApprovalsController : Controller
{
    private readonly IWorkflowService _workflowService;

    public MyApprovalsController(IWorkflowService workflowService)
    {
        _workflowService = workflowService;
    }

    public async Task<IActionResult> Index([FromQuery] WorkflowFilterDto filter, CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Onaylarim";
        var model = new MyApprovalsViewModel
        {
            Filter = filter,
            Approvals = await _workflowService.GetMyApprovalsAsync(filter, cancellationToken),
            Overview = await _workflowService.GetOverviewAsync(cancellationToken),
            EntityOptions = BuildEntityOptions(),
            StatusOptions = BuildStatusOptions(),
            PriorityOptions = BuildPriorityOptions()
        };

        return View(model);
    }

    [HttpGet]
    [Authorize(Policy = "RequireAdmin")]
    public async Task<FileResult> ExportExcel([FromQuery] WorkflowFilterDto filter, CancellationToken cancellationToken)
    {
        var bytes = await _workflowService.ExportExcelAsync(filter, cancellationToken);
        return File(bytes,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"StockPilot_ApprovalHistory_{DateTime.UtcNow:yyyyMMdd_HHmm}.xlsx");
    }

    [HttpGet]
    [Authorize(Policy = "RequireAdmin")]
    public async Task<FileResult> ExportCsv([FromQuery] WorkflowFilterDto filter, CancellationToken cancellationToken)
    {
        var bytes = await _workflowService.ExportCsvAsync(filter, cancellationToken);
        return File(bytes, "text/csv", $"StockPilot_ApprovalHistory_{DateTime.UtcNow:yyyyMMdd_HHmm}.csv");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = "RequireManagerOrAdmin")]
    public async Task<IActionResult> Approve(int id, [FromForm] WorkflowFilterDto filter, string? note, CancellationToken cancellationToken)
    {
        var result = await _workflowService.ProcessActionAsync(id, ApprovalDecision.Approve, note, cancellationToken);
        SetFlash(result);
        return RedirectToAction(nameof(Index), BuildRouteValues(filter));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = "RequireManagerOrAdmin")]
    public async Task<IActionResult> Reject(int id, [FromForm] WorkflowFilterDto filter, string? note, CancellationToken cancellationToken)
    {
        var result = await _workflowService.ProcessActionAsync(id, ApprovalDecision.Reject, note, cancellationToken);
        SetFlash(result);
        return RedirectToAction(nameof(Index), BuildRouteValues(filter));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = "RequireManagerOrAdmin")]
    public async Task<IActionResult> Revision(int id, [FromForm] WorkflowFilterDto filter, string? note, CancellationToken cancellationToken)
    {
        var result = await _workflowService.ProcessActionAsync(id, ApprovalDecision.RequestRevision, note, cancellationToken);
        SetFlash(result);
        return RedirectToAction(nameof(Index), BuildRouteValues(filter));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = "RequireManagerOrAdmin")]
    public async Task<IActionResult> Cancel(int id, [FromForm] WorkflowFilterDto filter, string? note, CancellationToken cancellationToken)
    {
        var result = await _workflowService.ProcessActionAsync(id, ApprovalDecision.Cancel, note, cancellationToken);
        SetFlash(result);
        return RedirectToAction(nameof(Index), BuildRouteValues(filter));
    }

    private static IReadOnlyList<SelectListItem> BuildEntityOptions()
    {
        return
        [
            new SelectListItem { Value = AuditEntities.PurchaseOrder, Text = "Satin Alma" },
            new SelectListItem { Value = AuditEntities.Return, Text = "Iade" },
            new SelectListItem { Value = AuditEntities.StockAdjustment, Text = "Stok Duzeltme" }
        ];
    }

    private static IReadOnlyList<SelectListItem> BuildStatusOptions()
    {
        return Enum.GetValues<WorkflowInstanceStatus>()
            .Select(x => new SelectListItem { Value = x.ToString(), Text = x.ToString() })
            .ToList();
    }

    private static IReadOnlyList<SelectListItem> BuildPriorityOptions()
    {
        return
        [
            new SelectListItem { Value = "Low", Text = "Dusuk" },
            new SelectListItem { Value = "Normal", Text = "Normal" },
            new SelectListItem { Value = "High", Text = "Yuksek" },
            new SelectListItem { Value = "Critical", Text = "Kritik" }
        ];
    }

    private void SetFlash(OperationResult result)
    {
        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Message;
        if (!result.Succeeded && result.Errors.Count > 0)
        {
            TempData["ErrorDetails"] = string.Join(" ", result.Errors);
        }
    }

    private static object BuildRouteValues(WorkflowFilterDto filter)
    {
        return new
        {
            filter.SearchTerm,
            filter.EntityName,
            filter.Priority,
            filter.Status,
            DateFrom = filter.DateFrom?.ToString("yyyy-MM-dd"),
            DateTo = filter.DateTo?.ToString("yyyy-MM-dd"),
            filter.Page,
            filter.PageSize
        };
    }
}
