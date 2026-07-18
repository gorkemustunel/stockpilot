namespace StockPilot.Application.Common.Models;

public class CacheOptionsDto
{
    public string Provider { get; set; } = "Hybrid";
    public string? RedisConnectionString { get; set; }
    public int DashboardSummaryMinutes { get; set; } = 5;
    public int DashboardInsightsMinutes { get; set; } = 10;
    public int DashboardChartsMinutes { get; set; } = 5;
    public int DefaultAbsoluteMinutes { get; set; } = 5;
    public int DefaultSlidingMinutes { get; set; } = 2;
}
