namespace StockPilot.Application.Reports.Dtos;

public class StockReportRowDto
{
    public int StockId { get; set; }
    public string SKU { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public string BrandName { get; set; } = string.Empty;
    public string SupplierName { get; set; } = string.Empty;
    public string WarehouseName { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public int CriticalStockLevel { get; set; }
    public bool IsCritical { get; set; }
    public decimal StockValue { get; set; }
}
