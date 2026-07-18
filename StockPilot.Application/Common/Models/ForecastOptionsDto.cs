namespace StockPilot.Application.Common.Models;

public class ForecastOptionsDto
{
    public int AnalysisPeriodDays { get; set; } = 90;
    public int DefaultLeadTimeDays { get; set; } = 14;
    public int TargetCoverageDays { get; set; } = 30;
    public int MinimumHistoryDays { get; set; } = 30;
    public decimal TrendTolerancePercent { get; set; } = 10m;
    public int CriticalStockoutDays { get; set; } = 7;
    public int WarningStockoutDays { get; set; } = 30;
}
