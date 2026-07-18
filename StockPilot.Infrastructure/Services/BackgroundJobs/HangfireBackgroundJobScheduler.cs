using Hangfire;
using StockPilot.Application.BackgroundJobs.Services;
using StockPilot.Shared.Constants;

namespace StockPilot.Infrastructure.Services.BackgroundJobs;

public class HangfireBackgroundJobScheduler : IBackgroundJobScheduler
{
    private readonly IRecurringJobManager _recurringJobManager;
    private readonly CriticalStockControlJob _criticalStockControlJob;
    private readonly WorkflowReminderJob _workflowReminderJob;
    private readonly WeeklyKpiSnapshotJob _weeklyKpiSnapshotJob;
    private readonly AuditCleanupJob _auditCleanupJob;
    private readonly NotificationCleanupJob _notificationCleanupJob;
    private readonly DashboardCacheRefreshJob _dashboardCacheRefreshJob;
    private readonly ForecastRefreshJob _forecastRefreshJob;

    public HangfireBackgroundJobScheduler(
        IRecurringJobManager recurringJobManager,
        CriticalStockControlJob criticalStockControlJob,
        WorkflowReminderJob workflowReminderJob,
        WeeklyKpiSnapshotJob weeklyKpiSnapshotJob,
        AuditCleanupJob auditCleanupJob,
        NotificationCleanupJob notificationCleanupJob,
        DashboardCacheRefreshJob dashboardCacheRefreshJob,
        ForecastRefreshJob forecastRefreshJob)
    {
        _recurringJobManager = recurringJobManager;
        _criticalStockControlJob = criticalStockControlJob;
        _workflowReminderJob = workflowReminderJob;
        _weeklyKpiSnapshotJob = weeklyKpiSnapshotJob;
        _auditCleanupJob = auditCleanupJob;
        _notificationCleanupJob = notificationCleanupJob;
        _dashboardCacheRefreshJob = dashboardCacheRefreshJob;
        _forecastRefreshJob = forecastRefreshJob;
    }

    public Task RegisterRecurringJobsAsync(CancellationToken cancellationToken = default)
    {
        _ = cancellationToken;

        var turkeyTimeZone = ResolveTurkeyTimeZone();
        var recurringOptions = new RecurringJobOptions
        {
            TimeZone = turkeyTimeZone
        };

        _recurringJobManager.AddOrUpdate<CriticalStockControlJob>(
            _criticalStockControlJob.JobId,
            job => job.ExecuteAsync(CancellationToken.None),
            _criticalStockControlJob.CronExpression,
            recurringOptions);

        _recurringJobManager.AddOrUpdate<WorkflowReminderJob>(
            _workflowReminderJob.JobId,
            job => job.ExecuteAsync(CancellationToken.None),
            _workflowReminderJob.CronExpression,
            recurringOptions);

        _recurringJobManager.AddOrUpdate<WeeklyKpiSnapshotJob>(
            _weeklyKpiSnapshotJob.JobId,
            job => job.ExecuteAsync(CancellationToken.None),
            _weeklyKpiSnapshotJob.CronExpression,
            recurringOptions);

        _recurringJobManager.AddOrUpdate<AuditCleanupJob>(
            _auditCleanupJob.JobId,
            job => job.ExecuteAsync(CancellationToken.None),
            _auditCleanupJob.CronExpression,
            recurringOptions);

        _recurringJobManager.AddOrUpdate<NotificationCleanupJob>(
            _notificationCleanupJob.JobId,
            job => job.ExecuteAsync(CancellationToken.None),
            _notificationCleanupJob.CronExpression,
            recurringOptions);

        _recurringJobManager.AddOrUpdate<DashboardCacheRefreshJob>(
            _dashboardCacheRefreshJob.JobId,
            job => job.ExecuteAsync(CancellationToken.None),
            _dashboardCacheRefreshJob.CronExpression,
            recurringOptions);

        _recurringJobManager.AddOrUpdate<ForecastRefreshJob>(
            _forecastRefreshJob.JobId,
            job => job.ExecuteAsync(CancellationToken.None),
            _forecastRefreshJob.CronExpression,
            recurringOptions);

        return Task.CompletedTask;
    }

    private static TimeZoneInfo ResolveTurkeyTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Turkey Standard Time");
        }
        catch
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");
        }
    }
}
