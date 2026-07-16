using StockPilot.Domain.Common.Entities;

namespace StockPilot.Domain.Entities;

public class Shelf : BaseEntity
{
    public string Code { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int WarehouseId { get; set; }
    public bool IsActive { get; set; } = true;

    public Warehouse Warehouse { get; set; } = null!;
    public ICollection<Stock> Stocks { get; set; } = new List<Stock>();
    public ICollection<StockMovement> StockMovements { get; set; } = new List<StockMovement>();
}
