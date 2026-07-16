namespace StockPilot.Application.StatusHistories.Dtos;

public class StatusHistoryTimelineDto
{
    public int EntityId { get; set; }
    public string OldStatus { get; set; } = string.Empty;
    public string NewStatus { get; set; } = string.Empty;
    public string OldStatusDisplayName { get; set; } = string.Empty;
    public string NewStatusDisplayName { get; set; } = string.Empty;
    public int? ChangedByUserId { get; set; }
    public string ChangedByUserName { get; set; } = string.Empty;
    public string? Note { get; set; }
    public DateTime ChangedDateUtc { get; set; }
    public string CorrelationId { get; set; } = string.Empty;
}
