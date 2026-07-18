namespace StockPilot.Application.BackgroundJobs.Services;

public interface IBackgroundJobMonitoringService
{
    Task<BackgroundJobOverviewDto> GetOverviewAsync(CancellationToken cancellationToken = default);
}
