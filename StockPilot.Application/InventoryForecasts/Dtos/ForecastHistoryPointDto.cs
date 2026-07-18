namespace StockPilot.Application.InventoryForecasts.Dtos;

public class ForecastHistoryPointDto
{
    public DateTime Date { get; set; }
    public decimal DailyDemand { get; set; }
    public int StockQuantity { get; set; }
    public int MovementQuantity { get; set; }
}
