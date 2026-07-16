namespace StockPilot.Application.PurchaseOrders.Dtos;

public class ChangePurchaseOrderStatusDto
{
    public int PurchaseOrderId { get; set; }
    public string NewStatus { get; set; } = string.Empty;
    public string? Note { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
