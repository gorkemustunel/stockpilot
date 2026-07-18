using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using StockPilot.Application.BackgroundJobs;
using StockPilot.Infrastructure.Persistence;

namespace StockPilot.Infrastructure.Services.BackgroundJobs;

public class AuditCleanupJob : IBackgroundJob
{
    private readonly AppDbContext _context;
    private readonly ILogger<AuditCleanupJob> _logger;

    public AuditCleanupJob(AppDbContext context, ILogger<AuditCleanupJob> logger)
    {
        _context = context;
        _logger = logger;
    }

    public string JobId => "audit-cleanup";
    public string DisplayName => "Audit Cleanup";
    public string CronExpression => "15 2 * * *";

    [AutomaticRetry(Attempts = 3)]
    [DisableConcurrentExecution(600)]
    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var cutoff = DateTime.UtcNow.AddDays(-180);
            var expiredAuditLogs = await _context.AuditLogs
                .Where(x => x.IsDeleted && x.UpdatedDate.HasValue && x.UpdatedDate.Value < cutoff)
                .ToListAsync(cancellationToken);

            if (expiredAuditLogs.Count == 0)
            {
                _logger.LogInformation("Audit cleanup icin uygun gecici kayit bulunamadi.");
                return;
            }

            _context.AuditLogs.RemoveRange(expiredAuditLogs);
            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Audit cleanup tamamlandi. {Count} kayit silindi.", expiredAuditLogs.Count);
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("Audit cleanup iptal edildi.");
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Audit cleanup sirasinda hata olustu.");
            throw;
        }
    }
}
