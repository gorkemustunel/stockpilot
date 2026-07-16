using StockPilot.Application.StatusHistories.Dtos;

namespace StockPilot.Application.PurchaseOrders.Dtos;

public class PurchaseOrderDetailDto
{
    public int Id { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public string PurchaseOrderNumber { get; set; } = string.Empty;
    public int SupplierId { get; set; }
    public string SupplierName { get; set; } = string.Empty;
    public int WarehouseId { get; set; }
    public string WarehouseName { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTime OrderDate { get; set; }
    public DateTime? ExpectedDeliveryDate { get; set; }
    public string? Notes { get; set; }
    public int ItemCount { get; set; }
    public int TotalQuantity { get; set; }
    public decimal TotalAmount { get; set; }
    public DateTime CreatedDate { get; set; }
    public DateTime? UpdatedDate { get; set; }
    public IReadOnlyList<PurchaseOrderItemDto> Items { get; set; } = [];
    public IReadOnlyList<StatusHistoryTimelineDto> Timeline { get; set; } = [];
}
