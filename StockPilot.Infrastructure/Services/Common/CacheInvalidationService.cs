using StockPilot.Application.Common.Services;
using StockPilot.Shared.Helpers;

namespace StockPilot.Infrastructure.Services.Common;

public class CacheInvalidationService : ICacheInvalidationService
{
    private readonly ICacheService _cacheService;

    public CacheInvalidationService(ICacheService cacheService)
    {
        _cacheService = cacheService;
    }

    public Task InvalidateDashboardAsync(CancellationToken cancellationToken = default)
    {
        return InvalidatePrefixesAsync(cancellationToken,
            CacheKeyHelper.DashboardSummaryPrefix,
            CacheKeyHelper.DashboardInsightsPrefix,
            CacheKeyHelper.DashboardChartsPrefix,
            CacheKeyHelper.DashboardMonitoringPrefix);
    }

    public Task InvalidateProductsAsync(CancellationToken cancellationToken = default)
    {
        return InvalidatePrefixesAsync(cancellationToken,
            CacheKeyHelper.ProductsListPrefix);
    }

    public Task InvalidateInventoryAsync(CancellationToken cancellationToken = default)
    {
        return InvalidatePrefixesAsync(cancellationToken,
            CacheKeyHelper.StockListPrefix,
            CacheKeyHelper.InventoryCriticalPrefix);
    }

    public Task InvalidateOrdersAsync(CancellationToken cancellationToken = default)
    {
        return InvalidatePrefixesAsync(cancellationToken,
            CacheKeyHelper.OrdersListPrefix);
    }

    public Task InvalidatePurchaseOrdersAsync(CancellationToken cancellationToken = default)
    {
        return InvalidatePrefixesAsync(cancellationToken,
            CacheKeyHelper.PurchaseOrdersListPrefix);
    }

    public Task InvalidateReturnsAsync(CancellationToken cancellationToken = default)
    {
        return InvalidatePrefixesAsync(cancellationToken,
            CacheKeyHelper.ReturnsListPrefix);
    }

    public Task InvalidateNotificationsAsync(CancellationToken cancellationToken = default)
    {
        return InvalidatePrefixesAsync(cancellationToken,
            CacheKeyHelper.NotificationsPrefix);
    }

    public Task InvalidateSettingsAsync(CancellationToken cancellationToken = default)
    {
        return InvalidatePrefixesAsync(cancellationToken,
            CacheKeyHelper.SettingsPrefix);
    }

    public Task InvalidateReportsAsync(CancellationToken cancellationToken = default)
    {
        return InvalidatePrefixesAsync(cancellationToken,
            CacheKeyHelper.ReportsPrefix);
    }

    public Task InvalidateForecastsAsync(CancellationToken cancellationToken = default)
    {
        return InvalidatePrefixesAsync(cancellationToken,
            CacheKeyHelper.ForecastPrefix);
    }

    private async Task InvalidatePrefixesAsync(CancellationToken cancellationToken, params string[] prefixes)
    {
        foreach (var prefix in prefixes)
        {
            await _cacheService.RemoveByPrefixAsync(prefix, cancellationToken);
        }
    }
}
