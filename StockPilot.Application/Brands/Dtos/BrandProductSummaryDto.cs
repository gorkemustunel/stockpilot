namespace StockPilot.Application.Brands.Dtos;

public class BrandProductSummaryDto
{
    public int Id { get; set; }
    public string SKU { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Supplier { get; set; } = string.Empty;
    public decimal SalePrice { get; set; }
    public bool IsActive { get; set; }
}
