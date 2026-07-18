namespace StockPilot.Application.InventoryForecasts.Dtos;

public class ForecastFilterDto
{
    public int? WarehouseId { get; set; }
    public int? CategoryId { get; set; }
    public string? Search { get; set; }
    public string? Severity { get; set; }
    public string? DemandTrend { get; set; }
    public int? StockoutWithinDays { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public string? SortBy { get; set; }
    public string? SortDirection { get; set; }
}
