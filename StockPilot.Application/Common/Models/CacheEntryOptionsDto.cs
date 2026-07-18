namespace StockPilot.Application.Common.Models;

public class CacheEntryOptionsDto
{
    public TimeSpan AbsoluteExpirationRelativeToNow { get; set; } = TimeSpan.FromMinutes(5);
    public TimeSpan? SlidingExpiration { get; set; } = TimeSpan.FromMinutes(2);
}
