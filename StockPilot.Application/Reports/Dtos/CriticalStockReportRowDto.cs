namespace StockPilot.Application.Reports.Dtos;

public class CriticalStockReportRowDto
{
    public int StockId { get; set; }
    public string SKU { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public string WarehouseName { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public int CriticalStockLevel { get; set; }
    public int ShortageAmount { get; set; }
}
