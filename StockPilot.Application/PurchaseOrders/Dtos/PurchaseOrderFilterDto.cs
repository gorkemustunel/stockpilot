using StockPilot.Domain.Enums;

namespace StockPilot.Application.PurchaseOrders.Dtos;

public class PurchaseOrderFilterDto
{
    public string? SearchTerm { get; set; }
    public int? SupplierId { get; set; }
    public int? WarehouseId { get; set; }
    public PurchaseOrderStatus? Status { get; set; }
    public DateTime? DateFrom { get; set; }
    public DateTime? DateTo { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}
