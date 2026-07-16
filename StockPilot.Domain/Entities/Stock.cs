using StockPilot.Domain.Common.Entities;

namespace StockPilot.Domain.Entities;

public class Stock : BaseEntity
{
    public int ProductId { get; set; }
    public int WarehouseId { get; set; }
    public int ShelfId { get; set; }
    public int Quantity { get; set; }

    public Product Product { get; set; } = null!;
    public Warehouse Warehouse { get; set; } = null!;
    public Shelf Shelf { get; set; } = null!;
}
