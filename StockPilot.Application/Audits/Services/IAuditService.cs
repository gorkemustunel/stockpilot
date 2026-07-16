using StockPilot.Application.Audits.Dtos;
using StockPilot.Shared.Models;

namespace StockPilot.Application.Audits.Services;

public interface IAuditService
{
    Task WriteAsync(AuditWriteDto dto, CancellationToken cancellationToken = default);
    Task<PagedResult<AuditLogListDto>> GetPagedAsync(AuditLogFilterDto filter, CancellationToken cancellationToken = default);
    Task<AuditLogDetailDto?> GetDetailAsync(int id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AuditActivityDto>> GetRecentActivitiesAsync(int take, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AuditActivityDto>> GetEntityTimelineAsync(string entityName, int entityId, CancellationToken cancellationToken = default);
    Task<AuditOverviewDto> GetOverviewAsync(CancellationToken cancellationToken = default);
    Task<byte[]> ExportExcelAsync(AuditLogFilterDto filter, CancellationToken cancellationToken = default);
    Task<byte[]> ExportCsvAsync(AuditLogFilterDto filter, CancellationToken cancellationToken = default);
}
