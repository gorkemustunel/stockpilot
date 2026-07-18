using Microsoft.AspNetCore.Mvc.Rendering;
using StockPilot.Application.InventoryForecasts.Dtos;
using StockPilot.Shared.Models;

namespace StockPilot.Web.Models.Forecasts;

public class ForecastPageViewModel
{
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public ForecastSummaryDto Summary { get; set; } = new();
    public PagedResult<InventoryForecastDto> Forecasts { get; set; } = new();
    public ForecastFilterDto Filter { get; set; } = new();
    public IReadOnlyList<InventoryForecastDto> Snapshot { get; set; } = [];
    public string ChartDataJson { get; set; } = "{}";
    public bool CanSeeCost { get; set; }
    public bool ShowRecommendationsOnly { get; set; }
    public IReadOnlyList<SelectListItem> Warehouses { get; set; } = [];
    public IReadOnlyList<SelectListItem> Categories { get; set; } = [];
}
