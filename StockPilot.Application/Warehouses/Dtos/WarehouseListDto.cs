namespace StockPilot.Application.Warehouses.Dtos;

public class WarehouseListDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string? Address { get; set; }
    public bool IsActive { get; set; }
    public int ShelfCount { get; set; }
    public int ProductCount { get; set; }
    public int TotalStockQuantity { get; set; }
    public DateTime CreatedDate { get; set; }
    public DateTime? UpdatedDate { get; set; }
}
