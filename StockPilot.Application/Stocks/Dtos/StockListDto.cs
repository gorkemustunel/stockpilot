namespace StockPilot.Application.Stocks.Dtos;

public class StockListDto
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public string SKU { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public int WarehouseId { get; set; }
    public string WarehouseName { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public int CriticalStockLevel { get; set; }
    public bool IsCritical { get; set; }
    public DateTime? UpdatedDate { get; set; }
}
