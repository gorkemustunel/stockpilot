namespace StockPilot.Application.Common.Services;

public interface ICacheInvalidationService
{
    Task InvalidateDashboardAsync(CancellationToken cancellationToken = default);
    Task InvalidateProductsAsync(CancellationToken cancellationToken = default);
    Task InvalidateInventoryAsync(CancellationToken cancellationToken = default);
    Task InvalidateOrdersAsync(CancellationToken cancellationToken = default);
    Task InvalidatePurchaseOrdersAsync(CancellationToken cancellationToken = default);
    Task InvalidateReturnsAsync(CancellationToken cancellationToken = default);
    Task InvalidateNotificationsAsync(CancellationToken cancellationToken = default);
    Task InvalidateSettingsAsync(CancellationToken cancellationToken = default);
    Task InvalidateReportsAsync(CancellationToken cancellationToken = default);
    Task InvalidateForecastsAsync(CancellationToken cancellationToken = default);
}
