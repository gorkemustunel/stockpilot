namespace StockPilot.Application.InventoryForecasts.Dtos;

public class ForecastPurchaseOrderDto
{
    public int PurchaseOrderId { get; set; }
    public string PurchaseOrderNumber { get; set; } = string.Empty;
    public string WarehouseName { get; set; } = string.Empty;
    public decimal OpenQuantity { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime OrderDate { get; set; }
    public DateTime? ExpectedDeliveryDate { get; set; }
}
