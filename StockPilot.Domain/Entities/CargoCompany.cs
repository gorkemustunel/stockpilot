using StockPilot.Domain.Common.Entities;

namespace StockPilot.Domain.Entities;

public class CargoCompany : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string? TrackingUrl { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<Order> Orders { get; set; } = new List<Order>();
}
