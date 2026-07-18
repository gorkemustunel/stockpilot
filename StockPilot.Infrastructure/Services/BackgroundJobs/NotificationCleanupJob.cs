using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using StockPilot.Application.BackgroundJobs;
using StockPilot.Infrastructure.Persistence;

namespace StockPilot.Infrastructure.Services.BackgroundJobs;

public class NotificationCleanupJob : IBackgroundJob
{
    private readonly AppDbContext _context;
    private readonly ILogger<NotificationCleanupJob> _logger;

    public NotificationCleanupJob(AppDbContext context, ILogger<NotificationCleanupJob> logger)
    {
        _context = context;
        _logger = logger;
    }

    public string JobId => "notification-cleanup";
    public string DisplayName => "Notification Cleanup";
    public string CronExpression => "45 2 * * *";

    [AutomaticRetry(Attempts = 3)]
    [DisableConcurrentExecution(600)]
    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var cutoff = DateTime.UtcNow.AddDays(-30);
            var expiredRecipients = await _context.NotificationRecipients
                .Where(x =>
                    x.IsArchived &&
                    x.ArchivedDate.HasValue &&
                    x.ArchivedDate.Value < cutoff)
                .ToListAsync(cancellationToken);

            if (expiredRecipients.Count == 0)
            {
                _logger.LogInformation("Notification cleanup icin uygun arsivli kayit bulunamadi.");
                return;
            }

            var notificationIds = expiredRecipients.Select(x => x.NotificationId).Distinct().ToList();
            _context.NotificationRecipients.RemoveRange(expiredRecipients);

            var orphanNotifications = await _context.Notifications
                .Where(x => notificationIds.Contains(x.Id) && !x.Recipients.Any())
                .ToListAsync(cancellationToken);

            if (orphanNotifications.Count > 0)
            {
                _context.Notifications.RemoveRange(orphanNotifications);
            }

            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Notification cleanup tamamlandi. {RecipientCount} recipient silindi.", expiredRecipients.Count);
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("Notification cleanup iptal edildi.");
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Notification cleanup sirasinda hata olustu.");
            throw;
        }
    }
}
