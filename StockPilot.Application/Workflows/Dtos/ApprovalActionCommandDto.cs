using StockPilot.Domain.Enums;

namespace StockPilot.Application.Workflows.Dtos;

public class ApprovalActionCommandDto
{
    public string EntityName { get; set; } = string.Empty;
    public int EntityId { get; set; }
    public ApprovalDecision Decision { get; set; }
    public string? ToStepKey { get; set; }
    public string? Note { get; set; }
}
