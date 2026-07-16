namespace StockPilot.Application.Workflows.Dtos;

public class WorkflowTimelineDto
{
    public int Id { get; set; }
    public string Decision { get; set; } = string.Empty;
    public string FromStep { get; set; } = string.Empty;
    public string? ToStep { get; set; }
    public string UserName { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public string? Note { get; set; }
    public DateTime DecisionDateUtc { get; set; }
}
