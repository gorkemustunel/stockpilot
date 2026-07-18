using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StockPilot.Application.Common.Models;
using StockPilot.Application.Common.Services;
using StockPilot.Shared.Constants;

namespace StockPilot.Infrastructure.Services.Common;

public class HybridCacheService : ICacheService
{
    private readonly CacheOptionsDto _options;
    private readonly ILogger<HybridCacheService> _logger;
    private readonly MemoryCacheService _memoryCache;
    private readonly RedisCacheService _redisCache;

    public HybridCacheService(
        IOptions<CacheOptionsDto> options,
        MemoryCacheService memoryCache,
        RedisCacheService redisCache,
        ILogger<HybridCacheService> logger)
    {
        _options = options.Value;
        _memoryCache = memoryCache;
        _redisCache = redisCache;
        _logger = logger;
    }

    public bool IsRedisAvailable => _options.Provider.Equals(CacheProviderMode.Memory, StringComparison.OrdinalIgnoreCase)
        ? false
        : _redisCache.IsRedisAvailable;

    public CacheStatisticsDto GetStatistics()
    {
        var memory = _memoryCache.GetStatistics();
        var redis = _redisCache.GetStatistics();

        return new CacheStatisticsDto
        {
            Hits = memory.Hits + redis.Hits,
            Misses = memory.Misses + redis.Misses,
            Refreshes = memory.Refreshes + redis.Refreshes,
            Invalidations = memory.Invalidations + redis.Invalidations,
            RedisAvailable = IsRedisAvailable
        };
    }

    public async Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
    {
        var cache = await ResolveBackendAsync(cancellationToken);
        return await cache.GetAsync<T>(key, cancellationToken);
    }

    public async Task SetAsync<T>(string key, T value, CacheEntryOptionsDto? options = null, CancellationToken cancellationToken = default)
    {
        var cache = await ResolveBackendAsync(cancellationToken);
        await cache.SetAsync(key, value, options, cancellationToken);
    }

    public async Task<T> GetOrCreateAsync<T>(string key, Func<CancellationToken, Task<T>> factory, CacheEntryOptionsDto? options = null, CancellationToken cancellationToken = default)
    {
        var cache = await ResolveBackendAsync(cancellationToken);

        try
        {
            return await cache.GetOrCreateAsync(key, factory, options, cancellationToken);
        }
        catch (Exception ex) when (cache is RedisCacheService)
        {
            _logger.LogWarning(ex, "Redis cache operasyonu basarisiz oldu. Memory fallback kullaniliyor. Key: {CacheKey}", key);
            return await _memoryCache.GetOrCreateAsync(key, factory, options, cancellationToken);
        }
    }

    public async Task RemoveAsync(string key, CancellationToken cancellationToken = default)
    {
        var cache = await ResolveBackendAsync(cancellationToken);
        await cache.RemoveAsync(key, cancellationToken);
    }

    public async Task RemoveByPrefixAsync(string prefix, CancellationToken cancellationToken = default)
    {
        if (_options.Provider.Equals(CacheProviderMode.Memory, StringComparison.OrdinalIgnoreCase))
        {
            await _memoryCache.RemoveByPrefixAsync(prefix, cancellationToken);
            return;
        }

        try
        {
            await _redisCache.RemoveByPrefixAsync(prefix, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Redis cache prefix invalidate basarisiz oldu. Memory fallback kullaniliyor. Prefix: {CachePrefix}", prefix);
            await _memoryCache.RemoveByPrefixAsync(prefix, cancellationToken);
        }
    }

    private async Task<ICacheService> ResolveBackendAsync(CancellationToken cancellationToken)
    {
        if (_options.Provider.Equals(CacheProviderMode.Memory, StringComparison.OrdinalIgnoreCase))
        {
            return _memoryCache;
        }

        if (await _redisCache.TryEnsureConnectedAsync(cancellationToken))
        {
            return _redisCache;
        }

        return _memoryCache;
    }
}
