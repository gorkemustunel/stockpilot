namespace StockPilot.Application.InventoryForecasts.Dtos;

public class InventoryForecastDto
{
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public int WarehouseId { get; set; }
    public string WarehouseName { get; set; } = string.Empty;
    public int CurrentStock { get; set; }
    public decimal AverageDailyDemand { get; set; }
    public decimal ForecastedDaysUntilStockout { get; set; }
    public int RecommendedReorderQuantity { get; set; }
    public int SafetyStock { get; set; }
    public int ReorderPoint { get; set; }
    public int LeadTimeDays { get; set; }
    public string DemandTrend { get; set; } = "InsufficientData";
    public string ConfidenceLevel { get; set; } = "InsufficientData";
    public string Severity { get; set; } = "Healthy";
    public string Explanation { get; set; } = string.Empty;
    public DateTime CalculatedAt { get; set; }
    public decimal OpenPurchaseOrderQuantity { get; set; }
    public IReadOnlyList<ForecastHistoryPointDto> History { get; set; } = [];
    public IReadOnlyList<ForecastFormulaValueDto> FormulaValues { get; set; } = [];
    public IReadOnlyList<ForecastPurchaseOrderDto> OpenPurchaseOrders { get; set; } = [];
}
