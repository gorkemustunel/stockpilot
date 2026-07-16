using StockPilot.Domain.Common.Entities;
using StockPilot.Domain.Enums;

namespace StockPilot.Domain.Entities;

public class ApprovalAction : BaseEntity
{
    public int WorkflowStepId { get; set; }
    public ApprovalDecision Decision { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public string? TargetStepKey { get; set; }
    public bool RequiresNote { get; set; }
    public bool IsActive { get; set; } = true;

    public WorkflowStep WorkflowStep { get; set; } = null!;
}
