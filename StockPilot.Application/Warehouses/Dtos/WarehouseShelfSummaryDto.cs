namespace StockPilot.Application.Warehouses.Dtos;

public class WarehouseShelfSummaryDto
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; }
    public int StockRecordCount { get; set; }
    public int TotalQuantity { get; set; }
}
