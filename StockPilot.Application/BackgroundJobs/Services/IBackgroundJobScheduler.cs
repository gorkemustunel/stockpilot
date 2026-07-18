namespace StockPilot.Application.BackgroundJobs.Services;

public interface IBackgroundJobScheduler
{
    Task RegisterRecurringJobsAsync(CancellationToken cancellationToken = default);
}
