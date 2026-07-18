namespace StockPilot.Application.BackgroundJobs;

public interface IBackgroundJob
{
    string JobId { get; }
    string DisplayName { get; }
    string CronExpression { get; }
    Task ExecuteAsync(CancellationToken cancellationToken = default);
}
