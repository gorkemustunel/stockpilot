namespace StockPilot.Infrastructure.Services.Common;

internal sealed class CacheEnvelope
{
    public string TypeName { get; set; } = string.Empty;
    public string JsonPayload { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset LastAccessUtc { get; set; }
    public DateTimeOffset AbsoluteExpirationUtc { get; set; }
    public int? SlidingExpirationSeconds { get; set; }
}
