using Microsoft.AspNetCore.Mvc.Rendering;
using StockPilot.Application.StockMovements.Dtos;
using StockPilot.Shared.Models;

namespace StockPilot.Web.Models.StockMovements;

public class StockMovementIndexViewModel
{
    public PagedResult<StockMovementListDto> Movements { get; set; } = new();
    public StockMovementFilterDto Filter { get; set; } = new();
    public IReadOnlyList<SelectListItem> Products { get; set; } = [];
    public IReadOnlyList<SelectListItem> Warehouses { get; set; } = [];
    public IReadOnlyList<SelectListItem> MovementTypes { get; set; } = [];
}
