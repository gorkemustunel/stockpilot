using StockPilot.Application.PurchaseOrders.Dtos;

namespace StockPilot.Web.Models.PurchaseOrders;

public class PurchaseOrderDetailViewModel
{
    public PurchaseOrderDetailDto PurchaseOrder { get; set; } = new();
    public IReadOnlyList<PurchaseOrderStatusTransitionDto> AllowedTransitions { get; set; } = [];
    public bool CanEdit { get; set; }
    public bool IsReceiptProcessed { get; set; }
}
