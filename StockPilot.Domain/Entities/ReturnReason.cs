using StockPilot.Domain.Common.Entities;

namespace StockPilot.Domain.Entities;

public class ReturnReason : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<Return> Returns { get; set; } = new List<Return>();
    public ICollection<ReturnHeader> ReturnHeaders { get; set; } = new List<ReturnHeader>();
}
