using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using StockPilot.Application.BackgroundJobs;
using StockPilot.Application.Notifications.Dtos;
using StockPilot.Application.Notifications.Services;
using StockPilot.Domain.Enums;
using StockPilot.Infrastructure.Persistence;
using StockPilot.Shared.Constants;

namespace StockPilot.Infrastructure.Services.BackgroundJobs;

public class WorkflowReminderJob : IBackgroundJob
{
    private readonly AppDbContext _context;
    private readonly INotificationService _notificationService;
    private readonly ILogger<WorkflowReminderJob> _logger;

    public WorkflowReminderJob(AppDbContext context, INotificationService notificationService, ILogger<WorkflowReminderJob> logger)
    {
        _context = context;
        _notificationService = notificationService;
        _logger = logger;
    }

    public string JobId => "workflow-reminder";
    public string DisplayName => "Workflow Hatırlatma";
    public string CronExpression => "0 * * * *";

    [AutomaticRetry(Attempts = 3)]
    [DisableConcurrentExecution(600)]
    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var threshold = DateTime.UtcNow.AddHours(-24);
            var reminders = await _context.WorkflowInstances
                .AsNoTracking()
                .Where(x =>
                    x.StartedAtUtc < threshold &&
                    (x.Status == WorkflowInstanceStatus.Created ||
                     x.Status == WorkflowInstanceStatus.WaitingApproval ||
                     x.Status == WorkflowInstanceStatus.RevisionRequested))
                .Select(x => new
                {
                    x.Id,
                    x.EntityName,
                    x.EntityId,
                    x.EntityDisplayName,
                    x.Priority,
                    x.Status
                })
                .ToListAsync(cancellationToken);

            if (reminders.Count == 0)
            {
                _logger.LogInformation("Workflow hatirlatma icin bekleyen kayit yok.");
                return;
            }

            var sentCount = 0;
            foreach (var reminder in reminders)
            {
                var exists = await _context.Notifications
                    .AsNoTracking()
                    .AnyAsync(x =>
                        x.Type == NotificationType.WorkflowWaitingApproval &&
                        x.EntityType == AuditEntities.Workflow &&
                        x.EntityId == reminder.Id &&
                        x.CreatedDate >= threshold,
                        cancellationToken);

                if (exists)
                {
                    continue;
                }

                var result = await _notificationService.CreateAsync(new CreateNotificationDto
                {
                    Type = NotificationType.WorkflowWaitingApproval,
                    Priority = NotificationPriority.High,
                    Channel = NotificationChannel.System,
                    Title = "Bekleyen workflow hatirlatmasi",
                    Message = $"{reminder.EntityDisplayName} kaydi {reminder.Priority} oncelikte bekliyor.",
                    EntityType = AuditEntities.Workflow,
                    EntityId = reminder.Id,
                    RecipientRoles = [RoleConstants.Admin, RoleConstants.Manager, RoleConstants.Accounting, RoleConstants.Warehouse, RoleConstants.Sales],
                    CreatedBy = "Hangfire"
                }, cancellationToken);

                if (result.Succeeded)
                {
                    sentCount++;
                }
            }

            _logger.LogInformation("Workflow hatirlatma gonderildi. {Count} yeni bildirim olusturuldu.", sentCount);
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("Workflow hatirlatma iptal edildi.");
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Workflow hatirlatma sirasinda hata olustu.");
            throw;
        }
    }
}
