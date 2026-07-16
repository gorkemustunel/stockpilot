using StockPilot.Domain.Common.Entities;

namespace StockPilot.Domain.Entities;

public class Product : BaseEntity
{
    public byte[] RowVersion { get; set; } = [];
    public string SKU { get; set; } = string.Empty;
    public string? Barcode { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal PurchasePrice { get; set; }
    public decimal SalePrice { get; set; }
    public decimal VatRate { get; set; }
    public int CriticalStockLevel { get; set; }
    public bool IsActive { get; set; } = true;
    public int CategoryId { get; set; }
    public int BrandId { get; set; }
    public int SupplierId { get; set; }

    public Category Category { get; set; } = null!;
    public Brand Brand { get; set; } = null!;
    public Supplier Supplier { get; set; } = null!;
    public ICollection<Stock> Stocks { get; set; } = new List<Stock>();
    public ICollection<StockMovement> StockMovements { get; set; } = new List<StockMovement>();
    public ICollection<OrderItem> OrderItems { get; set; } = new List<OrderItem>();
    public ICollection<Return> Returns { get; set; } = new List<Return>();
    public ICollection<ReturnItem> ReturnItems { get; set; } = new List<ReturnItem>();
    public ICollection<PurchaseOrderItem> PurchaseOrderItems { get; set; } = new List<PurchaseOrderItem>();
}
