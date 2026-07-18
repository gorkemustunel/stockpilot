namespace StockPilot.Application.Dashboard.Services;

public interface IBusinessInsightService
{
    Task<IReadOnlyList<BusinessInsightDto>> GetInsightsAsync(
        int userId,
        string roleName,
        CancellationToken cancellationToken = default);
}
