using StockPilot.Domain.Common.Entities;
using StockPilot.Domain.Enums;

namespace StockPilot.Domain.Entities;

public class Return : BaseEntity
{
    public int OrderId { get; set; }
    public int ProductId { get; set; }
    public int ReturnReasonId { get; set; }
    public DateTime ReturnDate { get; set; }
    public int Quantity { get; set; }
    public ProductCondition ProductCondition { get; set; }
    public ReturnStatus Status { get; set; }
    public string? Description { get; set; }

    public Order Order { get; set; } = null!;
    public Product Product { get; set; } = null!;
    public ReturnReason ReturnReason { get; set; } = null!;
}
