namespace StockPilot.Application.Dashboard.Services;

public interface IDashboardService
{
    Task<DashboardSummaryDto> GetDashboardAsync(
        int userId,
        string fullName,
        string roleName,
        CancellationToken cancellationToken = default);
}
