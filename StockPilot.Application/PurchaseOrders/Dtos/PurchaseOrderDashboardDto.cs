namespace StockPilot.Application.PurchaseOrders.Dtos;

public class PurchaseOrderDashboardDto
{
    public int TotalPurchaseOrders { get; set; }
    public int DraftCount { get; set; }
    public int ApprovedCount { get; set; }
    public int OrderedCount { get; set; }
    public int ReceivedCount { get; set; }
    public int CompletedCount { get; set; }
    public int CancelledCount { get; set; }
    public decimal TotalPurchaseAmount { get; set; }
    public decimal ThisMonthPurchaseAmount { get; set; }
    public decimal PendingDeliveryAmount { get; set; }
    public IReadOnlyList<PurchaseOrderTopSupplierDto> TopSuppliersByAmount { get; set; } = [];
    public IReadOnlyList<PurchaseOrderRecentDto> RecentPurchaseOrders { get; set; } = [];
    public IReadOnlyList<PurchaseOrderStatusCountDto> OrdersByStatus { get; set; } = [];
}
