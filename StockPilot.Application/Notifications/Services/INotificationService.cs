using StockPilot.Shared.Models;
using StockPilot.Application.Notifications.Dtos;

namespace StockPilot.Application.Notifications.Services;

public interface INotificationService
{
    Task<NotificationStatsDto> GetStatsAsync(int userId, string roleName, CancellationToken cancellationToken = default);
    Task<NotificationWidgetDto> GetWidgetAsync(int userId, string roleName, int take = 10, CancellationToken cancellationToken = default);
    Task<PagedResult<NotificationListDto>> GetPagedAsync(NotificationFilterDto filter, int userId, string roleName, CancellationToken cancellationToken = default);
    Task<NotificationDetailDto?> GetDetailAsync(int id, int userId, string roleName, CancellationToken cancellationToken = default);
    Task<OperationResult> CreateAsync(CreateNotificationDto dto, CancellationToken cancellationToken = default);
    Task<OperationResult> MarkAsReadAsync(int id, int userId, string roleName, CancellationToken cancellationToken = default);
    Task<OperationResult> MarkAllAsReadAsync(int userId, string roleName, CancellationToken cancellationToken = default);
    Task<OperationResult> ArchiveAsync(int id, int userId, string roleName, CancellationToken cancellationToken = default);
    Task<byte[]> ExportExcelAsync(NotificationFilterDto filter, int userId, string roleName, CancellationToken cancellationToken = default);
    Task<byte[]> ExportCsvAsync(NotificationFilterDto filter, int userId, string roleName, CancellationToken cancellationToken = default);
}
