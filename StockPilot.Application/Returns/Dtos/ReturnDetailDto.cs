using StockPilot.Application.StatusHistories.Dtos;
using StockPilot.Domain.Enums;

namespace StockPilot.Application.Returns.Dtos;

public class ReturnDetailDto
{
    public int Id { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public string ReturnNo { get; set; } = string.Empty;
    public string OrderNo { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public string? Reason { get; set; }
    public ReturnStatus StatusCode { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime CreatedDate { get; set; }
    public DateTime? UpdatedDate { get; set; }
    public IReadOnlyList<ReturnItemDto> Items { get; set; } = [];
    public IReadOnlyList<StatusHistoryTimelineDto> Timeline { get; set; } = [];
}
