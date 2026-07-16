using StockPilot.Domain.Enums;

namespace StockPilot.Application.Reports.Dtos;

public class ReportFilterDto
{
    public string? SearchTerm { get; set; }
    public DateTime? DateFrom { get; set; }
    public DateTime? DateTo { get; set; }
    public int? WarehouseId { get; set; }
    public int? ProductId { get; set; }
    public int? CategoryId { get; set; }
    public int? BrandId { get; set; }
    public int? SupplierId { get; set; }
    public OrderStatus? OrderStatus { get; set; }
    public ReturnStatus? ReturnStatus { get; set; }
    public StockMovementType? StockMovementType { get; set; }
    public bool? IsCritical { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
}
