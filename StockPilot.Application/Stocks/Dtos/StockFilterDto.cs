namespace StockPilot.Application.Stocks.Dtos;

public class StockFilterDto
{
    public string? SearchTerm { get; set; }
    public int? WarehouseId { get; set; }
    public bool? IsCritical { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
