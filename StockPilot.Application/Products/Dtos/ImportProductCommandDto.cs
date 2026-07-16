namespace StockPilot.Application.Products.Dtos;

public class ImportProductCommandDto
{
    public int? ExistingProductId { get; set; }
    public string? SKU { get; set; }
    public string? Barcode { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int CategoryId { get; set; }
    public int BrandId { get; set; }
    public int SupplierId { get; set; }
    public decimal PurchasePrice { get; set; }
    public decimal SalePrice { get; set; }
    public decimal VatRate { get; set; }
    public int CriticalStockLevel { get; set; }
    public bool IsActive { get; set; }
}
