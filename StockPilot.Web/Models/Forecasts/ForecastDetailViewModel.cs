using StockPilot.Application.InventoryForecasts.Dtos;

namespace StockPilot.Web.Models.Forecasts;

public class ForecastDetailViewModel
{
    public InventoryForecastDto Forecast { get; set; } = new();
    public bool CanSeeCost { get; set; }
}
