namespace StockPilot.Application.Reports.Dtos;

public class StockMovementReportRowDto
{
    public int MovementId { get; set; }
    public DateTime MovementDate { get; set; }
    public string SKU { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public string WarehouseName { get; set; } = string.Empty;
    public string MovementType { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public int? SignedQuantity { get; set; }
    public int? PreviousQuantity { get; set; }
    public int? NewQuantity { get; set; }
    public string? ReferenceNo { get; set; }
    public string? Description { get; set; }
}
