namespace StockPilot.Application.Stocks.Dtos;

public class StockMovementPreviewDto
{
    public string MovementType { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public string? Description { get; set; }
    public string? ReferenceNo { get; set; }
    public DateTime MovementDate { get; set; }
}
