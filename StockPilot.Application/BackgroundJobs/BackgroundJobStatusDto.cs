namespace StockPilot.Application.BackgroundJobs;

public class BackgroundJobStatusDto
{
    public string JobId { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string CronExpression { get; set; } = string.Empty;
    public DateTime? LastExecutionUtc { get; set; }
    public DateTime? NextExecutionUtc { get; set; }
    public string LastState { get; set; } = "Pending";
    public int RetryCount { get; set; }
    public bool Succeeded => string.Equals(LastState, "Succeeded", StringComparison.OrdinalIgnoreCase);
    public bool Failed => string.Equals(LastState, "Failed", StringComparison.OrdinalIgnoreCase);
}
