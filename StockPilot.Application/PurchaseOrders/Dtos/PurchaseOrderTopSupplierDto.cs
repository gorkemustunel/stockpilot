namespace StockPilot.Application.PurchaseOrders.Dtos;

public class PurchaseOrderTopSupplierDto
{
    public int SupplierId { get; set; }
    public string SupplierName { get; set; } = string.Empty;
    public int OrderCount { get; set; }
    public decimal TotalAmount { get; set; }
}
