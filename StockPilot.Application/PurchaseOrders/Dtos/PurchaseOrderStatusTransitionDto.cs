namespace StockPilot.Application.PurchaseOrders.Dtos;

public class PurchaseOrderStatusTransitionDto
{
    public string Status { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public bool IsAllowed { get; set; }
}
