using StockPilot.Domain.Enums;

namespace StockPilot.Application.StockMovements.Dtos;

public class StockMovementFilterDto
{
    public string? SearchTerm { get; set; }
    public int? WarehouseId { get; set; }
    public int? ProductId { get; set; }
    public StockMovementType? MovementType { get; set; }
    public DateTime? DateFrom { get; set; }
    public DateTime? DateTo { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}
