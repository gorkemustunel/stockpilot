using StockPilot.Domain.Common.Entities;
using StockPilot.Domain.Enums;

namespace StockPilot.Domain.Entities;

public class WorkflowInstance : BaseEntity
{
    public int WorkflowDefinitionId { get; set; }
    public string EntityName { get; set; } = string.Empty;
    public int EntityId { get; set; }
    public string EntityDisplayName { get; set; } = string.Empty;
    public string CurrentStepKey { get; set; } = string.Empty;
    public WorkflowInstanceStatus Status { get; set; } = WorkflowInstanceStatus.Created;
    public string Priority { get; set; } = "Normal";
    public string? PayloadJson { get; set; }
    public DateTime StartedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public int? CreatedByUserId { get; set; }
    public byte[] RowVersion { get; set; } = [];

    public WorkflowDefinition WorkflowDefinition { get; set; } = null!;
    public ICollection<ApprovalHistory> ApprovalHistories { get; set; } = new List<ApprovalHistory>();
}
