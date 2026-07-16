namespace StockPilot.Domain.Enums;

public enum WorkflowInstanceStatus
{
    Created = 1,
    WaitingApproval = 2,
    Approved = 3,
    Rejected = 4,
    RevisionRequested = 5,
    Cancelled = 6,
    Applied = 7,
    Completed = 8
}
