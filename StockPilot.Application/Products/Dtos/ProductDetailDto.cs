using StockPilot.Application.Audits.Dtos;

namespace StockPilot.Application.Products.Dtos;

public class ProductDetailDto
{
    public int Id { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public string SKU { get; set; } = string.Empty;
    public string? Barcode { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public string BrandName { get; set; } = string.Empty;
    public string SupplierName { get; set; } = string.Empty;
    public decimal PurchasePrice { get; set; }
    public decimal SalePrice { get; set; }
    public decimal VatRate { get; set; }
    public int CriticalStockLevel { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedDate { get; set; }
    public DateTime? UpdatedDate { get; set; }
    public decimal ProfitAmount { get; set; }
    public decimal ProfitRate { get; set; }
    public decimal PriceWithVat { get; set; }
    public IReadOnlyList<AuditActivityDto> Timeline { get; set; } = [];
}
