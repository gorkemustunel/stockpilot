using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using StockPilot.Application.Common.Models;

namespace StockPilot.Infrastructure.Services.Common;

internal static class CacheSerializationHelper
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static CacheEnvelope CreateEnvelope<T>(T value, CacheEntryOptionsDto? options)
    {
        var normalized = Normalize(options);
        var now = DateTimeOffset.UtcNow;

        return new CacheEnvelope
        {
            TypeName = typeof(T).AssemblyQualifiedName ?? typeof(T).FullName ?? typeof(T).Name,
            JsonPayload = JsonSerializer.Serialize(value, JsonOptions),
            CreatedAtUtc = now,
            LastAccessUtc = now,
            AbsoluteExpirationUtc = now.Add(normalized.AbsoluteExpirationRelativeToNow),
            SlidingExpirationSeconds = normalized.SlidingExpiration.HasValue
                ? (int)Math.Round(normalized.SlidingExpiration.Value.TotalSeconds, MidpointRounding.AwayFromZero)
                : null
        };
    }

    public static T? Deserialize<T>(CacheEnvelope envelope)
    {
        if (string.IsNullOrWhiteSpace(envelope.JsonPayload))
        {
            return default;
        }

        return JsonSerializer.Deserialize<T>(envelope.JsonPayload, JsonOptions);
    }

    public static bool IsExpired(CacheEnvelope envelope, DateTimeOffset now)
    {
        if (now >= envelope.AbsoluteExpirationUtc)
        {
            return true;
        }

        if (envelope.SlidingExpirationSeconds is not null &&
            envelope.SlidingExpirationSeconds > 0)
        {
            var slidingExpiration = TimeSpan.FromSeconds(envelope.SlidingExpirationSeconds.Value);
            if (now - envelope.LastAccessUtc >= slidingExpiration)
            {
                return true;
            }
        }

        return false;
    }

    public static CacheEntryOptionsDto Normalize(CacheEntryOptionsDto? options)
    {
        var normalized = options ?? new CacheEntryOptionsDto();

        if (normalized.AbsoluteExpirationRelativeToNow <= TimeSpan.Zero)
        {
            normalized.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5);
        }

        if (normalized.SlidingExpiration.HasValue && normalized.SlidingExpiration.Value <= TimeSpan.Zero)
        {
            normalized.SlidingExpiration = TimeSpan.FromMinutes(2);
        }

        return normalized;
    }

    public static MemoryCacheEntryOptions ToMemoryOptions(CacheEntryOptionsDto? options)
    {
        var normalized = Normalize(options);
        var memoryOptions = new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = normalized.AbsoluteExpirationRelativeToNow
        };

        if (normalized.SlidingExpiration.HasValue)
        {
            memoryOptions.SlidingExpiration = normalized.SlidingExpiration;
        }

        return memoryOptions;
    }

    public static TimeSpan GetRedisTtl(CacheEnvelope envelope, DateTimeOffset now)
    {
        var absoluteRemaining = envelope.AbsoluteExpirationUtc - now;
        if (absoluteRemaining <= TimeSpan.Zero)
        {
            return TimeSpan.Zero;
        }

        if (envelope.SlidingExpirationSeconds is not null && envelope.SlidingExpirationSeconds > 0)
        {
            var sliding = TimeSpan.FromSeconds(envelope.SlidingExpirationSeconds.Value);
            return sliding < absoluteRemaining ? sliding : absoluteRemaining;
        }

        return absoluteRemaining;
    }
}
