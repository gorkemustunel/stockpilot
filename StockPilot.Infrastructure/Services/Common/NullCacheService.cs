using StockPilot.Application.Common.Models;
using StockPilot.Application.Common.Services;

namespace StockPilot.Infrastructure.Services.Common;

internal sealed class NullCacheService : ICacheService
{
    public static readonly NullCacheService Instance = new();

    private NullCacheService()
    {
    }

    public bool IsRedisAvailable => false;

    public CacheStatisticsDto GetStatistics() => new();

    public Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
    {
        _ = key;
        _ = cancellationToken;
        return Task.FromResult<T?>(default);
    }

    public Task SetAsync<T>(string key, T value, CacheEntryOptionsDto? options = null, CancellationToken cancellationToken = default)
    {
        _ = key;
        _ = value;
        _ = options;
        _ = cancellationToken;
        return Task.CompletedTask;
    }

    public async Task<T> GetOrCreateAsync<T>(string key, Func<CancellationToken, Task<T>> factory, CacheEntryOptionsDto? options = null, CancellationToken cancellationToken = default)
    {
        _ = key;
        _ = options;
        return await factory(cancellationToken);
    }

    public Task RemoveAsync(string key, CancellationToken cancellationToken = default)
    {
        _ = key;
        _ = cancellationToken;
        return Task.CompletedTask;
    }

    public Task RemoveByPrefixAsync(string prefix, CancellationToken cancellationToken = default)
    {
        _ = prefix;
        _ = cancellationToken;
        return Task.CompletedTask;
    }
}
