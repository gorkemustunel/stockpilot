using Hangfire;
using Hangfire.Storage;
using Microsoft.EntityFrameworkCore;
using StockPilot.Application.BackgroundJobs;
using StockPilot.Application.BackgroundJobs.Services;

namespace StockPilot.Infrastructure.Services.BackgroundJobs;

public class BackgroundJobMonitoringService : IBackgroundJobMonitoringService
{
    public Task<BackgroundJobOverviewDto> GetOverviewAsync(CancellationToken cancellationToken = default)
    {
        _ = cancellationToken;

        var recurringJobs = JobStorage.Current.GetConnection().GetRecurringJobs()
            .Where(x => !x.Removed)
            .Select(x => new BackgroundJobStatusDto
            {
                JobId = x.Id,
                DisplayName = ResolveDisplayName(x.Id),
                CronExpression = x.Cron ?? string.Empty,
                LastExecutionUtc = x.LastExecution,
                NextExecutionUtc = x.NextExecution,
                LastState = x.LastJobState ?? "Pending",
                RetryCount = x.RetryAttempt
            })
            .OrderBy(x => x.DisplayName)
            .ToList();

        var overview = new BackgroundJobOverviewDto
        {
            Jobs = recurringJobs,
            LastExecutionUtc = recurringJobs.Where(x => x.LastExecutionUtc.HasValue).MaxBy(x => x.LastExecutionUtc)?.LastExecutionUtc,
            NextExecutionUtc = recurringJobs.Where(x => x.NextExecutionUtc.HasValue).MinBy(x => x.NextExecutionUtc)?.NextExecutionUtc,
            SuccessCount = recurringJobs.Count(x => x.Succeeded),
            FailureCount = recurringJobs.Count(x => x.Failed),
            RetryCount = recurringJobs.Sum(x => x.RetryCount)
        };

        return Task.FromResult(overview);
    }

    private static string ResolveDisplayName(string jobId)
    {
        return jobId switch
        {
            "critical-stock-control" => "Kritik Stok Kontrolü",
            "workflow-reminder" => "Workflow Hatırlatma",
            "weekly-kpi-snapshot" => "Haftalık KPI Snapshot",
            "audit-cleanup" => "Audit Cleanup",
            "notification-cleanup" => "Notification Cleanup",
            "dashboard-cache-refresh" => "Dashboard Cache Refresh",
            "forecast-refresh" => "Forecast Refresh",
            _ => jobId
        };
    }
}
