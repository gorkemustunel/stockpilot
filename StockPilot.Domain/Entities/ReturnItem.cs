using StockPilot.Domain.Common.Entities;
using StockPilot.Domain.Enums;

namespace StockPilot.Domain.Entities;

public class ReturnItem : BaseEntity
{
    public int ReturnHeaderId { get; set; }
    public int OrderItemId { get; set; }
    public int ProductId { get; set; }
    public int Quantity { get; set; }
    public ProductCondition ProductCondition { get; set; }

    public ReturnHeader ReturnHeader { get; set; } = null!;
    public OrderItem OrderItem { get; set; } = null!;
    public Product Product { get; set; } = null!;
}
