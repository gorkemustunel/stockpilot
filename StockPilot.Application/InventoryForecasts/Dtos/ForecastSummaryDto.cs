namespace StockPilot.Application.InventoryForecasts.Dtos;

public class ForecastSummaryDto
{
    public int TotalAnalyzedProducts { get; set; }
    public int CriticalProducts { get; set; }
    public int ReorderRecommendedProducts { get; set; }
    public int StockoutWithin7Days { get; set; }
    public int StockoutWithin30Days { get; set; }
    public int IncreasingDemandProducts { get; set; }
    public int DecreasingDemandProducts { get; set; }
    public int TotalRecommendedPurchaseQuantity { get; set; }
}
