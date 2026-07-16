namespace StockPilot.Application.Reports.Dtos;

public class ProductPerformanceReportRowDto
{
    public int ProductId { get; set; }
    public string SKU { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public string BrandName { get; set; } = string.Empty;
    public int OrderedQuantity { get; set; }
    public int ReturnedQuantity { get; set; }
    public int NetQuantity { get; set; }
    public decimal GrossRevenue { get; set; }
    public decimal ReturnRate { get; set; }
}
