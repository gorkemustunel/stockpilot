namespace StockPilot.Application.PurchaseOrders.Dtos;

public class PurchaseOrderStatusCountDto
{
    public string Status { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public int Count { get; set; }
}
