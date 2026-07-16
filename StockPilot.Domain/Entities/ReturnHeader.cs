using StockPilot.Domain.Common.Entities;
using StockPilot.Domain.Enums;

namespace StockPilot.Domain.Entities;

public class ReturnHeader : BaseEntity
{
    public byte[] RowVersion { get; set; } = [];
    public string ReturnNo { get; set; } = string.Empty;
    public int OrderId { get; set; }
    public int ReturnReasonId { get; set; }
    public ReturnStatus Status { get; set; }
    public string? Description { get; set; }
    public int? CreatedByUserId { get; set; }

    public Order Order { get; set; } = null!;
    public ReturnReason ReturnReason { get; set; } = null!;
    public ICollection<ReturnItem> Items { get; set; } = new List<ReturnItem>();
}
