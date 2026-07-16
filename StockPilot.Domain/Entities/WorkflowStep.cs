using StockPilot.Domain.Common.Entities;

namespace StockPilot.Domain.Entities;

public class WorkflowStep : BaseEntity
{
    public int WorkflowDefinitionId { get; set; }
    public string StepKey { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public int Sequence { get; set; }
    public string? RequiredRole { get; set; }
    public bool IsTerminal { get; set; }

    public WorkflowDefinition WorkflowDefinition { get; set; } = null!;
    public ICollection<ApprovalAction> Actions { get; set; } = new List<ApprovalAction>();
}
