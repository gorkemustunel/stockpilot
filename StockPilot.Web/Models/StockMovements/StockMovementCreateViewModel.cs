using Microsoft.AspNetCore.Mvc.Rendering;
using StockPilot.Application.StockMovements.Dtos;

namespace StockPilot.Web.Models.StockMovements;

public class StockMovementCreateViewModel
{
    public string? InfoMessage { get; set; }

    public CreateStockMovementDto Movement { get; set; } = new()
    {
        MovementDate = DateTime.Now
    };

    public IReadOnlyList<SelectListItem> Products { get; set; } = [];
    public IReadOnlyList<SelectListItem> Warehouses { get; set; } = [];
    public IReadOnlyList<SelectListItem> MovementTypes { get; set; } = [];
}
