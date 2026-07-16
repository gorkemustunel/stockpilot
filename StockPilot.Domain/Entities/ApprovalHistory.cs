using StockPilot.Domain.Common.Entities;
using StockPilot.Domain.Enums;

namespace StockPilot.Domain.Entities;

public class ApprovalHistory : BaseEntity
{
    public int WorkflowInstanceId { get; set; }
    public ApprovalDecision Decision { get; set; }
    public string FromStepKey { get; set; } = string.Empty;
    public string? ToStepKey { get; set; }
    public int? UserId { get; set; }
    public string UserName { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public string? Note { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public DateTime DecisionDateUtc { get; set; }
    public bool Success { get; set; } = true;

    public WorkflowInstance WorkflowInstance { get; set; } = null!;
}
