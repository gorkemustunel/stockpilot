using StockPilot.Application.Common.Services;

namespace StockPilot.Infrastructure.Services.Common;

internal sealed class NullCacheInvalidationService : ICacheInvalidationService
{
    public static readonly NullCacheInvalidationService Instance = new();

    private NullCacheInvalidationService()
    {
    }

    public Task InvalidateDashboardAsync(CancellationToken cancellationToken = default)
    {
        _ = cancellationToken;
        return Task.CompletedTask;
    }

    public Task InvalidateProductsAsync(CancellationToken cancellationToken = default)
    {
        _ = cancellationToken;
        return Task.CompletedTask;
    }

    public Task InvalidateInventoryAsync(CancellationToken cancellationToken = default)
    {
        _ = cancellationToken;
        return Task.CompletedTask;
    }

    public Task InvalidateOrdersAsync(CancellationToken cancellationToken = default)
    {
        _ = cancellationToken;
        return Task.CompletedTask;
    }

    public Task InvalidatePurchaseOrdersAsync(CancellationToken cancellationToken = default)
    {
        _ = cancellationToken;
        return Task.CompletedTask;
    }

    public Task InvalidateReturnsAsync(CancellationToken cancellationToken = default)
    {
        _ = cancellationToken;
        return Task.CompletedTask;
    }

    public Task InvalidateNotificationsAsync(CancellationToken cancellationToken = default)
    {
        _ = cancellationToken;
        return Task.CompletedTask;
    }

    public Task InvalidateSettingsAsync(CancellationToken cancellationToken = default)
    {
        _ = cancellationToken;
        return Task.CompletedTask;
    }

    public Task InvalidateReportsAsync(CancellationToken cancellationToken = default)
    {
        _ = cancellationToken;
        return Task.CompletedTask;
    }

    public Task InvalidateForecastsAsync(CancellationToken cancellationToken = default)
    {
        _ = cancellationToken;
        return Task.CompletedTask;
    }
}
