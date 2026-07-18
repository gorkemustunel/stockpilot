namespace StockPilot.Application.BackgroundJobs;

public class BackgroundJobOverviewDto
{
    public IReadOnlyList<BackgroundJobStatusDto> Jobs { get; set; } = [];
    public DateTime? LastExecutionUtc { get; set; }
    public DateTime? NextExecutionUtc { get; set; }
    public int SuccessCount { get; set; }
    public int FailureCount { get; set; }
    public int RetryCount { get; set; }
}
