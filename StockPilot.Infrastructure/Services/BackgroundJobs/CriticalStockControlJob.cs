using System.Globalization;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using StockPilot.Application.Audits.Dtos;
using StockPilot.Application.Audits.Services;
using StockPilot.Application.BackgroundJobs;
using StockPilot.Application.Dashboard;
using StockPilot.Application.Dashboard.Services;
using StockPilot.Application.Notifications.Dtos;
using StockPilot.Application.Notifications.Services;
using StockPilot.Domain.Enums;
using StockPilot.Infrastructure.Persistence;
using StockPilot.Shared.Constants;

namespace StockPilot.Infrastructure.Services.BackgroundJobs;

public class CriticalStockControlJob : IBackgroundJob
{
    private static readonly TimeSpan DeduplicationWindow = TimeSpan.FromHours(24);
    private readonly AppDbContext _context;
    private readonly IAuditService _auditService;
    private readonly IBusinessInsightService _businessInsightService;
    private readonly IDashboardBroadcaster _dashboardBroadcaster;
    private readonly INotificationService _notificationService;
    private readonly ILogger<CriticalStockControlJob> _logger;

    public CriticalStockControlJob(
        AppDbContext context,
        IAuditService auditService,
        IBusinessInsightService businessInsightService,
        IDashboardBroadcaster dashboardBroadcaster,
        INotificationService notificationService,
        ILogger<CriticalStockControlJob> logger)
    {
        _context = context;
        _auditService = auditService;
        _businessInsightService = businessInsightService;
        _dashboardBroadcaster = dashboardBroadcaster;
        _notificationService = notificationService;
        _logger = logger;
    }

    public string JobId => "critical-stock-control";
    public string DisplayName => "Kritik Stok Kontrolü";
    public string CronExpression => "0 2 * * *";

    [AutomaticRetry(Attempts = 3)]
    [DisableConcurrentExecution(600)]
    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var todayStart = now.Date;
        try
        {
            var criticalStocks = await _context.Stocks
                .AsNoTracking()
                .Where(x => x.Quantity <= x.Product.CriticalStockLevel && x.Product.IsActive)
                .Select(x => new
                {
                    x.Id,
                    x.ProductId,
                    x.Product.Name,
                    x.Product.SKU,
                    x.Quantity,
                    x.Product.CriticalStockLevel,
                    WarehouseName = x.Warehouse.Name
                })
                .ToListAsync(cancellationToken);

            if (criticalStocks.Count == 0)
            {
                _logger.LogInformation("Kritik stok kontrolu tamamlandi. Aksiyon gerektiren kayit bulunamadi.");
                return;
            }

            var notificationExists = await _context.Notifications
                .AsNoTracking()
                .AnyAsync(x =>
                    x.Type == NotificationType.CriticalStock &&
                    x.EntityType == AuditEntities.Stock &&
                    x.Title == "Kritik stok ozeti" &&
                    x.CreatedDate >= todayStart,
                    cancellationToken);

            if (!notificationExists)
            {
                var topItems = string.Join(", ", criticalStocks.Take(3).Select(x => $"{x.SKU} ({x.WarehouseName})"));
                var result = await _notificationService.CreateAsync(new CreateNotificationDto
                {
                    Type = NotificationType.CriticalStock,
                    Priority = NotificationPriority.Critical,
                    Channel = NotificationChannel.System,
                    Title = "Kritik stok ozeti",
                    Message = $"Kritik stokta {criticalStocks.Count} urun var. Oncelikli kayitlar: {topItems}.",
                    EntityType = AuditEntities.Stock,
                    EntityId = null,
                    RecipientRoles = [RoleConstants.Admin, RoleConstants.Manager, RoleConstants.Warehouse],
                    CreatedBy = "Hangfire",
                    CreatedByUserId = null
                }, cancellationToken);

                if (!result.Succeeded)
                {
                    _logger.LogWarning("Kritik stok notification olusturulamadi: {Message}", result.Message);
                }
            }

            var insights = await _businessInsightService.GetInsightsAsync(0, RoleConstants.Admin, cancellationToken);

            await _auditService.WriteAsync(new AuditWriteDto
            {
                EntityName = AuditEntities.Audit,
                Action = "CriticalStockCheck",
                Success = true,
                AdditionalData = new
                {
                    CriticalStockCount = criticalStocks.Count,
                    InsightCount = insights.Count,
                    RunAtUtc = now
                }
            }, cancellationToken);

            await _dashboardBroadcaster.BroadcastAsync(new DashboardLiveUpdateDto
            {
                EventType = "critical-stock-job",
                Toast = new DashboardToastDto
                {
                    Title = "Background Job",
                    Message = $"Kritik stok kontrolu calisti. {criticalStocks.Count} kritik urun tespit edildi.",
                    Variant = "warning"
                }
            }, cancellationToken);

            _logger.LogInformation("Kritik stok kontrolu tamamlandi. {Count} kritik urun bulundu.", criticalStocks.Count);
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("Kritik stok kontrolu iptal edildi.");
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Kritik stok kontrolu sirasinda hata olustu.");
            throw;
        }
    }
}
