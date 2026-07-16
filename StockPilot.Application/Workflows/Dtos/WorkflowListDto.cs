namespace StockPilot.Application.Workflows.Dtos;

public class WorkflowListDto
{
    public int Id { get; set; }
    public string EntityName { get; set; } = string.Empty;
    public int EntityId { get; set; }
    public string EntityDisplayName { get; set; } = string.Empty;
    public string WorkflowName { get; set; } = string.Empty;
    public string CurrentStep { get; set; } = string.Empty;
    public string RequiredRole { get; set; } = string.Empty;
    public string Priority { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTime StartedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public string? DetailUrl { get; set; }
}
