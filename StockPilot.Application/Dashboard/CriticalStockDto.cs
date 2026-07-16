namespace StockPilot.Application.Dashboard;

public class CriticalStockDto
{
    public int StockId { get; set; }
    public string SKU { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public string WarehouseName { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public int CriticalStockLevel { get; set; }
    public int Difference { get; set; }
}
