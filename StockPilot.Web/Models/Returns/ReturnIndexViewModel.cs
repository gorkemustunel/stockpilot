using Microsoft.AspNetCore.Mvc.Rendering;
using StockPilot.Application.Returns.Dtos;
using StockPilot.Shared.Models;

namespace StockPilot.Web.Models.Returns;

public class ReturnIndexViewModel
{
    public ReturnFilterDto Filter { get; set; } = new();
    public PagedResult<ReturnListDto> Returns { get; set; } = new();
    public IReadOnlyList<SelectListItem> Statuses { get; set; } = [];
}
