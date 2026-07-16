using StockPilot.Domain.Enums;

namespace StockPilot.Application.Workflows.Dtos;

public class WorkflowInstanceCommandDto
{
    public string EntityName { get; set; } = string.Empty;
    public int EntityId { get; set; }
    public string EntityDisplayName { get; set; } = string.Empty;
    public string WorkflowName { get; set; } = string.Empty;
    public string InitialStepKey { get; set; } = string.Empty;
    public string Priority { get; set; } = "Normal";
    public WorkflowInstanceStatus? InitialStatus { get; set; }
    public string? PayloadJson { get; set; }
}
