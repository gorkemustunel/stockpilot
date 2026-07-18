using StockPilot.Application.Audits.Dtos;
using StockPilot.Application.BackgroundJobs;
using StockPilot.Application.Notifications.Dtos;
using StockPilot.Application.Workflows.Dtos;

namespace StockPilot.Application.Dashboard;

public class DashboardSummaryDto
{
    public string FullName { get; set; } = string.Empty;
    public string RoleName { get; set; } = string.Empty;
    public string CurrencyCode { get; set; } = "TRY";
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public IReadOnlyList<DashboardKpiDto> Kpis { get; set; } = [];
    public IReadOnlyList<RecentOrderDto> RecentOrders { get; set; } = [];
    public IReadOnlyList<RecentStockMovementDto> RecentStockMovements { get; set; } = [];
    public IReadOnlyList<CriticalStockDto> CriticalStocks { get; set; } = [];
    public IReadOnlyList<OrderTrendPointDto> OrderTrend { get; set; } = [];
    public IReadOnlyList<StockMovementTrendPointDto> StockMovementTrend { get; set; } = [];
    public IReadOnlyList<DashboardChartDto> AnalyticsCharts { get; set; } = [];
    public IReadOnlyList<BusinessInsightDto> BusinessInsights { get; set; } = [];
    public BackgroundJobOverviewDto? BackgroundJobs { get; set; }
    public AuditOverviewDto? AuditOverview { get; set; }
    public IReadOnlyList<AuditActivityDto> RecentActivities { get; set; } = [];
    public WorkflowOverviewDto? WorkflowOverview { get; set; }
    public NotificationStatsDto? NotificationStats { get; set; }
    public int OnlineUsersCount { get; set; }
}
