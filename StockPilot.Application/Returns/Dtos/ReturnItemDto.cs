using StockPilot.Domain.Enums;

namespace StockPilot.Application.Returns.Dtos;

public class ReturnItemDto
{
    public int ReturnItemId { get; set; }
    public int ProductId { get; set; }
    public string SKU { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public int OrderedQuantity { get; set; }
    public int ReturnQuantity { get; set; }
    public ProductCondition ProductCondition { get; set; }
    public string ProductConditionDisplayName { get; set; } = string.Empty;
}
