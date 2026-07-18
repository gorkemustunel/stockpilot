using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;
using StockPilot.Application.Common.Models;
using StockPilot.Application.Common.Services;
using StockPilot.Shared.Constants;

namespace StockPilot.Infrastructure.Services.Common;

public class RedisCacheService : ICacheService
{
    private readonly CacheOptionsDto _options;
    private readonly ILogger<RedisCacheService> _logger;
    private readonly SemaphoreSlim _connectLock = new(1, 1);
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _locks = new(StringComparer.OrdinalIgnoreCase);
    private readonly string? _redisConnectionString;
    private ConnectionMultiplexer? _multiplexer;
    private long _hits;
    private long _misses;
    private long _refreshes;
    private long _invalidations;
    private volatile bool _redisAvailable;

    public RedisCacheService(IOptions<CacheOptionsDto> options, ILogger<RedisCacheService> logger)
    {
        _options = options.Value;
        _logger = logger;
        _redisConnectionString = string.IsNullOrWhiteSpace(_options.RedisConnectionString)
            ? null
            : _options.RedisConnectionString.Trim();
    }

    public bool IsRedisAvailable => _redisAvailable;

    public CacheStatisticsDto GetStatistics()
    {
        return new CacheStatisticsDto
        {
            Hits = Interlocked.Read(ref _hits),
            Misses = Interlocked.Read(ref _misses),
            Refreshes = Interlocked.Read(ref _refreshes),
            Invalidations = Interlocked.Read(ref _invalidations),
            RedisAvailable = _redisAvailable
        };
    }

    public async Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
    {
        var db = await GetDatabaseAsync(cancellationToken);
        if (db is null)
        {
            Interlocked.Increment(ref _misses);
            _logger.LogDebug("Redis cache miss (unavailable): {CacheKey}", key);
            return default;
        }

        var envelope = await ReadEnvelopeAsync(db, key, cancellationToken);
        if (envelope is null)
        {
            Interlocked.Increment(ref _misses);
            _logger.LogDebug("Redis cache miss: {CacheKey}", key);
            return default;
        }

        Interlocked.Increment(ref _hits);
        _logger.LogDebug("Redis cache hit: {CacheKey}", key);
        return CacheSerializationHelper.Deserialize<T>(envelope);
    }

    public async Task SetAsync<T>(
        string key,
        T value,
        CacheEntryOptionsDto? options = null,
        CancellationToken cancellationToken = default)
    {
        var db = await GetDatabaseAsync(cancellationToken);
        if (db is null)
        {
            return;
        }

        var envelope = CacheSerializationHelper.CreateEnvelope(value!, options);
        await WriteEnvelopeAsync(db, key, envelope, cancellationToken);
        Interlocked.Increment(ref _refreshes);
        _logger.LogDebug("Redis cache refresh: {CacheKey}", key);
    }

    public async Task<T> GetOrCreateAsync<T>(
        string key,
        Func<CancellationToken, Task<T>> factory,
        CacheEntryOptionsDto? options = null,
        CancellationToken cancellationToken = default)
    {
        var db = await GetDatabaseAsync(cancellationToken);
        if (db is null)
        {
            return default!;
        }

        var cached = await GetAsync<T>(key, cancellationToken);
        if (cached is not null)
        {
            return cached;
        }

        var cacheLock = _locks.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));
        await cacheLock.WaitAsync(cancellationToken);

        try
        {
            cached = await GetAsync<T>(key, cancellationToken);
            if (cached is not null)
            {
                return cached;
            }

            var lockKey = $"lock:{key}";
            var lockToken = Guid.NewGuid().ToString("N");
            var lockExpiry = TimeSpan.FromSeconds(30);

            while (true)
            {
                if (await db.StringSetAsync(lockKey, lockToken, lockExpiry, When.NotExists))
                {
                    try
                    {
                        cached = await GetAsync<T>(key, cancellationToken);
                        if (cached is not null)
                        {
                            return cached;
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
                        await ReleaseLockAsync(db, lockKey, lockToken, cancellationToken);
                    }
                }

                await Task.Delay(50, cancellationToken);

                cached = await GetAsync<T>(key, cancellationToken);
                if (cached is not null)
                {
                    return cached;
                }
            }
        }
        finally
        {
            cacheLock.Release();
        }
    }

    public async Task RemoveAsync(string key, CancellationToken cancellationToken = default)
    {
        var db = await GetDatabaseAsync(cancellationToken);
        if (db is null)
        {
            return;
        }

        await db.KeyDeleteAsync(key);
        Interlocked.Increment(ref _invalidations);
        _logger.LogDebug("Redis cache invalidate: {CacheKey}", key);
    }

    public async Task RemoveByPrefixAsync(string prefix, CancellationToken cancellationToken = default)
    {
        var mux = await GetConnectionAsync(cancellationToken);
        if (mux is null)
        {
            return;
        }

        var db = mux.GetDatabase();
        var deleted = 0L;

        foreach (var endpoint in mux.GetEndPoints())
        {
            var server = mux.GetServer(endpoint);
            if (!server.IsConnected)
            {
                continue;
            }

            foreach (var key in server.Keys(pattern: $"{prefix}*"))
            {
                if (await db.KeyDeleteAsync(key))
                {
                    deleted++;
                }
            }
        }

        if (deleted > 0)
        {
            Interlocked.Add(ref _invalidations, deleted);
            _logger.LogDebug("Redis cache invalidate prefix: {CachePrefix} ({Count})", prefix, deleted);
        }
    }

    public async Task<bool> TryEnsureConnectedAsync(CancellationToken cancellationToken = default)
    {
        var mux = await GetConnectionAsync(cancellationToken);
        return mux is not null && mux.IsConnected;
    }

    private async Task<IDatabase?> GetDatabaseAsync(CancellationToken cancellationToken)
    {
        var mux = await GetConnectionAsync(cancellationToken);
        return mux?.GetDatabase();
    }

    private async Task<ConnectionMultiplexer?> GetConnectionAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_redisConnectionString) || _options.Provider.Equals(CacheProviderMode.Memory, StringComparison.OrdinalIgnoreCase))
        {
            _redisAvailable = false;
            return null;
        }

        if (_multiplexer is { IsConnected: true })
        {
            _redisAvailable = true;
            return _multiplexer;
        }

        await _connectLock.WaitAsync(cancellationToken);
        try
        {
            if (_multiplexer is { IsConnected: true })
            {
                _redisAvailable = true;
                return _multiplexer;
            }

            try
            {
                var configurationOptions = ConfigurationOptions.Parse(_redisConnectionString);
                configurationOptions.AbortOnConnectFail = false;
                configurationOptions.ConnectRetry = 1;
                configurationOptions.ConnectTimeout = 3000;
                configurationOptions.SyncTimeout = 3000;

                _multiplexer = await ConnectionMultiplexer.ConnectAsync(configurationOptions);
                _redisAvailable = _multiplexer.IsConnected;
                if (_redisAvailable)
                {
                    _logger.LogInformation("Redis cache connected.");
                }

                return _multiplexer.IsConnected ? _multiplexer : null;
            }
            catch (Exception ex)
            {
                _redisAvailable = false;
                _logger.LogWarning(ex, "Redis cache baglantisi kurulamadı. Memory fallback kullanilacak.");
                return null;
            }
        }
        finally
        {
            _connectLock.Release();
        }
    }

    private static async Task<CacheEnvelope?> ReadEnvelopeAsync(IDatabase db, string key, CancellationToken cancellationToken)
    {
        var payload = await db.StringGetAsync(key);
        if (payload.IsNullOrEmpty)
        {
            return null;
        }

        var envelope = JsonSerializer.Deserialize<CacheEnvelope>(payload!);
        if (envelope is null)
        {
            return null;
        }

        var now = DateTimeOffset.UtcNow;
        if (CacheSerializationHelper.IsExpired(envelope, now))
        {
            await db.KeyDeleteAsync(key);
            return null;
        }

        if (envelope.SlidingExpirationSeconds is not null && envelope.SlidingExpirationSeconds > 0)
        {
            envelope.LastAccessUtc = now;
            await WriteEnvelopeAsync(db, key, envelope, cancellationToken);
        }

        return envelope;
    }

    private static async Task WriteEnvelopeAsync(IDatabase db, string key, CacheEnvelope envelope, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        envelope.LastAccessUtc = now;
        var ttl = CacheSerializationHelper.GetRedisTtl(envelope, now);
        var payload = JsonSerializer.Serialize(envelope);
        await db.StringSetAsync(key, payload, ttl > TimeSpan.Zero ? ttl : TimeSpan.FromSeconds(30));
    }

    private static async Task ReleaseLockAsync(IDatabase db, string lockKey, string lockToken, CancellationToken cancellationToken)
    {
        var current = await db.StringGetAsync(lockKey);
        if (current == lockToken)
        {
            await db.KeyDeleteAsync(lockKey);
        }
    }
}
