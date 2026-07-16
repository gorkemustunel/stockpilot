namespace StockPilot.Application.Workflows.Dtos;

public class WorkflowOverviewDto
{
    public int PendingApprovalCount { get; set; }
    public int TodayApprovalCount { get; set; }
    public int RejectedCount { get; set; }
    public int MyPendingCount { get; set; }
}
