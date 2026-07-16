using StockPilot.Application.Notifications.Dtos;
using StockPilot.Application.Notifications.Services;
using StockPilot.Shared.Models;

namespace StockPilot.Infrastructure.Services.Notifications;

internal sealed class NullNotificationService : INotificationService
{
    public static readonly NullNotificationService Instance = new();

    public Task<NotificationStatsDto> GetStatsAsync(int userId, string roleName, CancellationToken cancellationToken = default)
        => Task.FromResult(new NotificationStatsDto());

    public Task<NotificationWidgetDto> GetWidgetAsync(int userId, string roleName, int take = 10, CancellationToken cancellationToken = default)
        => Task.FromResult(new NotificationWidgetDto());

    public Task<PagedResult<NotificationListDto>> GetPagedAsync(NotificationFilterDto filter, int userId, string roleName, CancellationToken cancellationToken = default)
        => Task.FromResult(new PagedResult<NotificationListDto> { Items = [], Page = 1, PageSize = 10, TotalCount = 0, TotalPages = 1 });

    public Task<NotificationDetailDto?> GetDetailAsync(int id, int userId, string roleName, CancellationToken cancellationToken = default)
        => Task.FromResult<NotificationDetailDto?>(null);

    public Task<OperationResult> CreateAsync(CreateNotificationDto dto, CancellationToken cancellationToken = default)
        => Task.FromResult(OperationResult.Success("Tamam."));

    public Task<OperationResult> MarkAsReadAsync(int id, int userId, string roleName, CancellationToken cancellationToken = default)
        => Task.FromResult(OperationResult.Success("Tamam."));

    public Task<OperationResult> MarkAllAsReadAsync(int userId, string roleName, CancellationToken cancellationToken = default)
        => Task.FromResult(OperationResult.Success("Tamam."));

    public Task<OperationResult> ArchiveAsync(int id, int userId, string roleName, CancellationToken cancellationToken = default)
        => Task.FromResult(OperationResult.Success("Tamam."));

    public Task<byte[]> ExportExcelAsync(NotificationFilterDto filter, int userId, string roleName, CancellationToken cancellationToken = default)
        => Task.FromResult(Array.Empty<byte>());

    public Task<byte[]> ExportCsvAsync(NotificationFilterDto filter, int userId, string roleName, CancellationToken cancellationToken = default)
        => Task.FromResult(Array.Empty<byte>());
}
