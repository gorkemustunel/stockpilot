namespace StockPilot.Application.Workflows.Dtos;

public class ApprovalHistoryExportRowDto
{
    public DateTime DecisionDateUtc { get; set; }
    public string EntityName { get; set; } = string.Empty;
    public int EntityId { get; set; }
    public string EntityDisplayName { get; set; } = string.Empty;
    public string Decision { get; set; } = string.Empty;
    public string FromStep { get; set; } = string.Empty;
    public string? ToStep { get; set; }
    public string UserName { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public string? Note { get; set; }
}
