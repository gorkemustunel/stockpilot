using System.Collections.Concurrent;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Primitives;
using StockPilot.Application.Common.Models;
using StockPilot.Application.Common.Services;

namespace StockPilot.Infrastructure.Services.Common;

public class MemoryCacheService : ICacheService
{
    private readonly IMemoryCache _cache;
    private readonly ILogger<MemoryCacheService> _logger;
    private readonly ConcurrentDictionary<string, byte> _knownKeys = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _locks = new(StringComparer.OrdinalIgnoreCase);
    private long _hits;
    private long _misses;
    private long _refreshes;
    private long _invalidations;

    public MemoryCacheService(IMemoryCache cache, ILogger<MemoryCacheService> logger)
    {
        _cache = cache;
        _logger = logger;
    }

    public bool IsRedisAvailable => false;

    public CacheStatisticsDto GetStatistics()
    {
        return new CacheStatisticsDto
        {
            Hits = Interlocked.Read(ref _hits),
            Misses = Interlocked.Read(ref _misses),
            Refreshes = Interlocked.Read(ref _refreshes),
            Invalidations = Interlocked.Read(ref _invalidations),
            RedisAvailable = false
        };
    }

    public Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
    {
        _ = cancellationToken;
        if (TryGetValue<T>(key, out var value))
        {
            Interlocked.Increment(ref _hits);
            _logger.LogDebug("Cache hit: {CacheKey}", key);
            return Task.FromResult<T?>(value);
        }

        Interlocked.Increment(ref _misses);
        _logger.LogDebug("Cache miss: {CacheKey}", key);
        return Task.FromResult<T?>(default);
    }

    public Task SetAsync<T>(
        string key,
        T value,
        CacheEntryOptionsDto? options = null,
        CancellationToken cancellationToken = default)
    {
        _ = cancellationToken;

        var envelope = CacheSerializationHelper.CreateEnvelope(value!, options);
        _cache.Set(key, envelope, CacheSerializationHelper.ToMemoryOptions(options));
        _knownKeys[key] = 0;
        Interlocked.Increment(ref _refreshes);
        _logger.LogDebug("Cache refresh: {CacheKey}", key);
        return Task.CompletedTask;
    }

    public async Task<T> GetOrCreateAsync<T>(
        string key,
        Func<CancellationToken, Task<T>> factory,
        CacheEntryOptionsDto? options = null,
        CancellationToken cancellationToken = default)
    {
        if (TryGetValue<T>(key, out var cached))
        {
            Interlocked.Increment(ref _hits);
            _logger.LogDebug("Cache hit: {CacheKey}", key);
            return cached!;
        }

        Interlocked.Increment(ref _misses);
        var cacheLock = _locks.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));
        await cacheLock.WaitAsync(cancellationToken);

        try
        {
            if (TryGetValue<T>(key, out cached))
            {
                Interlocked.Increment(ref _hits);
                _logger.LogDebug("Cache hit after lock: {CacheKey}", key);
                return cached!;
            }

            var value = await factory(cancellationToken);
            if (value is not null)
            {
                await SetAsync(key, value, options, cancellationToken);
            }
            return value!;
        }
        finally
        {
            cacheLock.Release();
        }
    }

    public Task RemoveAsync(string key, CancellationToken cancellationToken = default)
    {
        _ = cancellationToken;
        if (_cache.TryGetValue(key, out _))
        {
            _cache.Remove(key);
        }

        _knownKeys.TryRemove(key, out _);
        Interlocked.Increment(ref _invalidations);
        _logger.LogDebug("Cache invalidate: {CacheKey}", key);
        return Task.CompletedTask;
    }

    public Task RemoveByPrefixAsync(string prefix, CancellationToken cancellationToken = default)
    {
        _ = cancellationToken;
        var keys = _knownKeys.Keys
            .Where(key => key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            .ToArray();

        foreach (var key in keys)
        {
            _cache.Remove(key);
            _knownKeys.TryRemove(key, out _);
        }

        if (keys.Length > 0)
        {
            Interlocked.Add(ref _invalidations, keys.Length);
            _logger.LogDebug("Cache invalidate prefix: {CachePrefix} ({Count})", prefix, keys.Length);
        }

        return Task.CompletedTask;
    }

    private bool TryGetValue<T>(string key, out T? value)
    {
        if (!_cache.TryGetValue(key, out CacheEnvelope? envelope) || envelope is null)
        {
            value = default;
            return false;
        }

        if (CacheSerializationHelper.IsExpired(envelope, DateTimeOffset.UtcNow))
        {
            _cache.Remove(key);
            _knownKeys.TryRemove(key, out _);
            value = default;
            return false;
        }

        value = CacheSerializationHelper.Deserialize<T>(envelope);
        if (value is null)
        {
            _cache.Remove(key);
            _knownKeys.TryRemove(key, out _);
            return false;
        }

        envelope.LastAccessUtc = DateTimeOffset.UtcNow;
        var remainingAbsolute = envelope.AbsoluteExpirationUtc - DateTimeOffset.UtcNow;
        _cache.Set(key, envelope, CacheSerializationHelper.ToMemoryOptions(new CacheEntryOptionsDto
        {
            AbsoluteExpirationRelativeToNow = remainingAbsolute > TimeSpan.Zero ? remainingAbsolute : TimeSpan.FromSeconds(30),
            SlidingExpiration = envelope.SlidingExpirationSeconds.HasValue
                ? TimeSpan.FromSeconds(envelope.SlidingExpirationSeconds.Value)
                : null
        }));
        return true;
    }
}
