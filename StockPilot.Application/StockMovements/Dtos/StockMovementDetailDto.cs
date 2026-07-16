using StockPilot.Domain.Enums;

namespace StockPilot.Application.StockMovements.Dtos;

public class StockMovementDetailDto
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public string SKU { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public int WarehouseId { get; set; }
    public string WarehouseName { get; set; } = string.Empty;
    public StockMovementType MovementType { get; set; }
    public int Quantity { get; set; }
    public int? SignedQuantity { get; set; }
    public int? PreviousQuantity { get; set; }
    public int? NewQuantity { get; set; }
    public string? Description { get; set; }
    public string? ReferenceNo { get; set; }
    public DateTime MovementDate { get; set; }
    public DateTime CreatedDate { get; set; }
}
