using StockPilot.Domain.Common.Entities;
using StockPilot.Domain.Enums;

namespace StockPilot.Domain.Entities;

public class Order : BaseEntity
{
    public byte[] RowVersion { get; set; } = [];
    public string OrderNumber { get; set; } = string.Empty;
    public string? PackageNumber { get; set; }
    public int CustomerId { get; set; }
    public int? CargoCompanyId { get; set; }
    public DateTime OrderDate { get; set; }
    public OrderStatus Status { get; set; }
    public decimal TotalAmount { get; set; }
    public string? Note { get; set; }

    public Customer Customer { get; set; } = null!;
    public CargoCompany? CargoCompany { get; set; }
    public ICollection<OrderItem> OrderItems { get; set; } = new List<OrderItem>();
    public ICollection<Return> Returns { get; set; } = new List<Return>();
    public ICollection<ReturnHeader> ReturnHeaders { get; set; } = new List<ReturnHeader>();
}
