using StockPilot.Application.StatusHistories.Dtos;

namespace StockPilot.Application.Orders.Dtos;

public class OrderDetailDto
{
    public int Id { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public string OrderNo { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Status { get; set; } = string.Empty;
    public string StatusDisplayName { get; set; } = string.Empty;
    public DateTime CreatedDate { get; set; }
    public DateTime? UpdatedDate { get; set; }
    public IReadOnlyList<OrderItemDto> Items { get; set; } = [];
    public decimal TotalAmount { get; set; }
    public IReadOnlyList<StatusHistoryTimelineDto> Timeline { get; set; } = [];
}
