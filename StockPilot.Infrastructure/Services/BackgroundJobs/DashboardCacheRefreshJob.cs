using Hangfire;
using Microsoft.Extensions.Logging;
using StockPilot.Application.BackgroundJobs;
using StockPilot.Application.BackgroundJobs.Services;
using StockPilot.Application.Dashboard.Services;
using StockPilot.Shared.Constants;

namespace StockPilot.Infrastructure.Services.BackgroundJobs;

public class DashboardCacheRefreshJob : IBackgroundJob
{
    private readonly IDashboardService _dashboardService;
    private readonly IBusinessInsightService _businessInsightService;
    private readonly ILogger<DashboardCacheRefreshJob> _logger;

    public DashboardCacheRefreshJob(
        IDashboardService dashboardService,
        IBusinessInsightService businessInsightService,
        ILogger<DashboardCacheRefreshJob> logger)
    {
        _dashboardService = dashboardService;
        _businessInsightService = businessInsightService;
        _logger = logger;
    }

    public string JobId => "dashboard-cache-refresh";
    public string DisplayName => "Dashboard Cache Refresh";
    public string CronExpression => "*/30 * * * *";

    [AutomaticRetry(Attempts = 3)]
    [DisableConcurrentExecution(600)]
    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            _ = await _dashboardService.GetDashboardAsync(0, "System", RoleConstants.Admin, cancellationToken);
            _ = await _businessInsightService.GetInsightsAsync(0, RoleConstants.Admin, cancellationToken);
            _logger.LogInformation("Dashboard cache refresh tamamlandi.");
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("Dashboard cache refresh iptal edildi.");
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Dashboard cache refresh sirasinda hata olustu.");
            throw;
        }
    }
}
