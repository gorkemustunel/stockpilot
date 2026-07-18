namespace StockPilot.Application.Common.Models;

public class CacheStatisticsDto
{
    public long Hits { get; set; }
    public long Misses { get; set; }
    public long Refreshes { get; set; }
    public long Invalidations { get; set; }
    public bool RedisAvailable { get; set; }

    public double HitRatio => Hits + Misses == 0 ? 0d : Hits / (double)(Hits + Misses);
    public double MissRatio => Hits + Misses == 0 ? 0d : Misses / (double)(Hits + Misses);
}
