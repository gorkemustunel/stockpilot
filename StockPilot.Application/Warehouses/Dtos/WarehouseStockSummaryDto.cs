namespace StockPilot.Application.Warehouses.Dtos;

public class WarehouseStockSummaryDto
{
    public int ProductId { get; set; }
    public string SKU { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public int Quantity { get; set; }
}
