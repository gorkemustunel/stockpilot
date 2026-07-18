using StockPilot.Application.InventoryForecasts.Dtos;
using StockPilot.Shared.Models;

namespace StockPilot.Application.InventoryForecasts.Services;

public interface IInventoryForecastService
{
    Task<PagedResult<InventoryForecastDto>> GetForecastsAsync(ForecastFilterDto filter, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<InventoryForecastDto>> GetForecastSnapshotAsync(ForecastFilterDto filter, CancellationToken cancellationToken = default);
    Task<InventoryForecastDto?> GetProductForecastAsync(int productId, int? warehouseId = null, CancellationToken cancellationToken = default);
    Task<ForecastSummaryDto> GetSummaryAsync(ForecastFilterDto filter, CancellationToken cancellationToken = default);
    Task<PagedResult<InventoryForecastDto>> GetReorderRecommendationsAsync(ForecastFilterDto filter, CancellationToken cancellationToken = default);
    Task RefreshForecastAsync(CancellationToken cancellationToken = default);
}
