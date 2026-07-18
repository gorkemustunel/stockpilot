using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using StockPilot.Application.Audits.Dtos;
using StockPilot.Application.Audits.Services;
using StockPilot.Application.BackgroundJobs;
using StockPilot.Application.InventoryForecasts.Services;
using StockPilot.Domain.Enums;
using StockPilot.Infrastructure.Persistence;
using StockPilot.Shared.Constants;

namespace StockPilot.Infrastructure.Services.BackgroundJobs;

public class ForecastRefreshJob : IBackgroundJob
{
    private readonly IInventoryForecastService _forecastService;
    private readonly IAuditService _auditService;
    private readonly AppDbContext _context;
    private readonly ILogger<ForecastRefreshJob> _logger;

    public ForecastRefreshJob(
        IInventoryForecastService forecastService,
        IAuditService auditService,
        AppDbContext context,
        ILogger<ForecastRefreshJob> logger)
    {
        _forecastService = forecastService;
        _auditService = auditService;
        _context = context;
        _logger = logger;
    }

    public string JobId => "forecast-refresh";
    public string DisplayName => "Forecast Refresh";
    public string CronExpression => "0 2 * * *";

    [AutomaticRetry(Attempts = 3)]
    [DisableConcurrentExecution(600)]
    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var todayStart = DateTime.UtcNow.Date;
            var alreadyRan = await _context.AuditLogs
                .AsNoTracking()
                .AnyAsync(x => x.EntityName == AuditEntities.Audit &&
                               x.Action == "ForecastRefresh" &&
                               x.TimestampUtc >= todayStart,
                    cancellationToken);

            if (alreadyRan)
            {
                _logger.LogInformation("Forecast refresh already executed today.");
                return;
            }

            await _forecastService.RefreshForecastAsync(cancellationToken);

            await _auditService.WriteAsync(new AuditWriteDto
            {
                EntityName = AuditEntities.Audit,
                Action = "ForecastRefresh",
                Success = true,
                AdditionalData = new
                {
                    RefreshedAtUtc = DateTime.UtcNow,
                    Source = "Hangfire"
                }
            }, cancellationToken);

            _logger.LogInformation("Forecast refresh completed.");
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("Forecast refresh cancelled.");
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Forecast refresh failed.");
            throw;
        }
    }
}
