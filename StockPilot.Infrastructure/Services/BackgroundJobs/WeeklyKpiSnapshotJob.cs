using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using StockPilot.Application.Audits.Dtos;
using StockPilot.Application.Audits.Services;
using StockPilot.Application.BackgroundJobs;
using StockPilot.Application.Dashboard.Services;
using StockPilot.Infrastructure.Persistence;
using StockPilot.Shared.Constants;

namespace StockPilot.Infrastructure.Services.BackgroundJobs;

public class WeeklyKpiSnapshotJob : IBackgroundJob
{
    private readonly IDashboardService _dashboardService;
    private readonly IAuditService _auditService;
    private readonly AppDbContext _context;
    private readonly ILogger<WeeklyKpiSnapshotJob> _logger;

    public WeeklyKpiSnapshotJob(IDashboardService dashboardService, IAuditService auditService, AppDbContext context, ILogger<WeeklyKpiSnapshotJob> logger)
    {
        _dashboardService = dashboardService;
        _auditService = auditService;
        _context = context;
        _logger = logger;
    }

    public string JobId => "weekly-kpi-snapshot";
    public string DisplayName => "Haftalık KPI Snapshot";
    public string CronExpression => "0 3 * * 0";

    [AutomaticRetry(Attempts = 3)]
    [DisableConcurrentExecution(600)]
    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var weekStart = DateTime.UtcNow.Date.AddDays(-7);
            var snapshotExists = await _context.AuditLogs
                .AsNoTracking()
                .AnyAsync(x =>
                    x.EntityName == AuditEntities.Audit &&
                    x.Action == "KpiSnapshot" &&
                    x.TimestampUtc >= weekStart,
                    cancellationToken);

            if (snapshotExists)
            {
                _logger.LogInformation("Haftalik KPI snapshot zaten mevcut.");
                return;
            }

            var dashboard = await _dashboardService.GetDashboardAsync(0, "System", RoleConstants.Admin, cancellationToken);

            await _auditService.WriteAsync(new AuditWriteDto
            {
                EntityName = AuditEntities.Audit,
                Action = "KpiSnapshot",
                Success = true,
                AdditionalData = new
                {
                    SnapshotWeekStartUtc = weekStart,
                    dashboard.CurrencyCode,
                    dashboard.RoleName,
                    KPI = dashboard.Kpis.Select(x => new
                    {
                        x.Key,
                        x.Title,
                        x.Value,
                        x.ValueKind
                    }).ToList()
                }
            }, cancellationToken);

            _logger.LogInformation("Haftalik KPI snapshot olusturuldu.");
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("Haftalik KPI snapshot iptal edildi.");
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Haftalik KPI snapshot sirasinda hata olustu.");
            throw;
        }
    }
}
