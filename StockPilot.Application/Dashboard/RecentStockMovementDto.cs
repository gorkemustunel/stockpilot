namespace StockPilot.Application.Dashboard;

public class RecentStockMovementDto
{
    public int Id { get; set; }
    public string SKU { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public string WarehouseName { get; set; } = string.Empty;
    public string MovementType { get; set; } = string.Empty;
    public int? SignedQuantity { get; set; }
    public DateTime MovementDate { get; set; }
    public string? ReferenceNo { get; set; }
}
