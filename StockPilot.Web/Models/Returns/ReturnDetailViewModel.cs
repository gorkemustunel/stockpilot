using Microsoft.AspNetCore.Mvc.Rendering;
using StockPilot.Application.Returns.Dtos;

namespace StockPilot.Web.Models.Returns;

public class ReturnDetailViewModel
{
    public ReturnDetailDto Return { get; set; } = new();
    public IReadOnlyList<ReturnStatusTransitionDto> AllowedStatusTransitions { get; set; } = [];
    public IReadOnlyList<SelectListItem> ConditionOptions { get; set; } = [];
    public bool CanUpdateConditions { get; set; }
    public bool CanReview { get; set; }
    public bool CanWarehouseAction { get; set; }
}
