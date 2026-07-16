using StockPilot.Domain.Common.Entities;
using StockPilot.Domain.Enums;

namespace StockPilot.Domain.Entities;

public class StockMovement : BaseEntity
{
    public int ProductId { get; set; }
    public int WarehouseId { get; set; }
    public int ShelfId { get; set; }
    public StockMovementType MovementType { get; set; }
    public int Quantity { get; set; }
    public int? PreviousQuantity { get; set; }
    public int? NewQuantity { get; set; }
    public int? SignedQuantity { get; set; }
    public string? Description { get; set; }
    public string? ReferenceNo { get; set; }
    public string? ReceiptDedupKey { get; set; }
    public DateTime MovementDate { get; set; }

    public Product Product { get; set; } = null!;
    public Warehouse Warehouse { get; set; } = null!;
    public Shelf Shelf { get; set; } = null!;
}
