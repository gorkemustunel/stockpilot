using Microsoft.AspNetCore.Mvc.Rendering;
using StockPilot.Application.Workflows.Dtos;
using StockPilot.Shared.Models;

namespace StockPilot.Web.Models.Workflows;

public class MyApprovalsViewModel
{
    public WorkflowFilterDto Filter { get; set; } = new();
    public PagedResult<WorkflowListDto> Approvals { get; set; } = new();
    public WorkflowOverviewDto Overview { get; set; } = new();
    public IReadOnlyList<SelectListItem> EntityOptions { get; set; } = [];
    public IReadOnlyList<SelectListItem> StatusOptions { get; set; } = [];
    public IReadOnlyList<SelectListItem> PriorityOptions { get; set; } = [];
}
