using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StockPilot.Application.Common.Models;
using StockPilot.Application.Common.Services;
using StockPilot.Application.InventoryForecasts.Dtos;
using StockPilot.Application.InventoryForecasts.Services;
using StockPilot.Domain.Entities;
using StockPilot.Domain.Enums;
using StockPilot.Infrastructure.Persistence;
using StockPilot.Shared.Helpers;
using StockPilot.Shared.Models;

namespace StockPilot.Infrastructure.Services.InventoryForecasts;

public class InventoryForecastService : IInventoryForecastService
{
    private static readonly CultureInfo TrCulture = CultureInfo.GetCultureInfo("tr-TR");
    private readonly AppDbContext _context;
    private readonly ICacheService _cacheService;
    private readonly ICacheInvalidationService _cacheInvalidationService;
    private readonly ForecastOptionsDto _options;
    private readonly ILogger<InventoryForecastService> _logger;

    public InventoryForecastService(
        AppDbContext context,
        ICacheService cacheService,
        ICacheInvalidationService cacheInvalidationService,
        IOptions<ForecastOptionsDto> options,
        ILogger<InventoryForecastService> logger)
    {
        _context = context;
        _cacheService = cacheService;
        _cacheInvalidationService = cacheInvalidationService;
        _options = NormalizeOptions(options.Value);
        _logger = logger;
    }

    public async Task<PagedResult<InventoryForecastDto>> GetForecastsAsync(ForecastFilterDto filter, CancellationToken cancellationToken = default)
    {
        filter = NormalizeFilter(filter);
        var cacheKey = CacheKeyHelper.ForecastListKey(CacheKeyHelper.BuildFilterKey(filter));

        return await _cacheService.GetOrCreateAsync(
            cacheKey,
            async token =>
            {
                var forecasts = await GetForecastSnapshotAsync(filter, token);
                var filtered = ApplyForecastFilters(forecasts, filter);
                return ApplyPaging(filtered, filter);
            },
            new CacheEntryOptionsDto
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5),
                SlidingExpiration = TimeSpan.FromMinutes(2)
            },
            cancellationToken);
    }

    public async Task<IReadOnlyList<InventoryForecastDto>> GetForecastSnapshotAsync(ForecastFilterDto filter, CancellationToken cancellationToken = default)
    {
        filter = NormalizeFilter(filter);
        var cacheKey = CacheKeyHelper.ForecastSnapshotKey(CacheKeyHelper.BuildFilterKey(filter));

        return await _cacheService.GetOrCreateAsync(
            cacheKey,
            async token =>
            {
                var forecasts = await BuildForecastsAsync(filter, token);
                return ApplyForecastFilters(forecasts, filter);
            },
            new CacheEntryOptionsDto
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5),
                SlidingExpiration = TimeSpan.FromMinutes(2)
            },
            cancellationToken);
    }

    public async Task<InventoryForecastDto?> GetProductForecastAsync(int productId, int? warehouseId = null, CancellationToken cancellationToken = default)
    {
        var cacheKey = CacheKeyHelper.ForecastProductKey(productId, warehouseId);
        return await _cacheService.GetOrCreateAsync(
            cacheKey,
            async token =>
            {
                var forecasts = await GetForecastSnapshotAsync(new ForecastFilterDto(), token);
                return forecasts.FirstOrDefault(x => x.ProductId == productId && (!warehouseId.HasValue || x.WarehouseId == warehouseId.Value));
            },
            new CacheEntryOptionsDto
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10),
                SlidingExpiration = TimeSpan.FromMinutes(3)
            },
            cancellationToken);
    }

    public async Task<ForecastSummaryDto> GetSummaryAsync(ForecastFilterDto filter, CancellationToken cancellationToken = default)
    {
        filter = NormalizeFilter(filter);
        var summaryFilter = new ForecastFilterDto
        {
            WarehouseId = filter.WarehouseId,
            CategoryId = filter.CategoryId,
            Search = filter.Search,
            Severity = filter.Severity,
            DemandTrend = filter.DemandTrend,
            StockoutWithinDays = filter.StockoutWithinDays,
            SortBy = filter.SortBy,
            SortDirection = filter.SortDirection
        };
        var cacheKey = CacheKeyHelper.ForecastSummaryKey(CacheKeyHelper.BuildFilterKey(summaryFilter));

        return await _cacheService.GetOrCreateAsync(
            cacheKey,
            async token =>
            {
                var forecasts = await GetForecastSnapshotAsync(filter, token);
                var filtered = ApplyForecastFilters(forecasts, filter);
                return BuildSummary(filtered);
            },
            new CacheEntryOptionsDto
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10),
                SlidingExpiration = TimeSpan.FromMinutes(3)
            },
            cancellationToken);
    }

    public async Task<PagedResult<InventoryForecastDto>> GetReorderRecommendationsAsync(ForecastFilterDto filter, CancellationToken cancellationToken = default)
    {
        filter = NormalizeFilter(filter);
        var cacheKey = CacheKeyHelper.ForecastRecommendationsKey(CacheKeyHelper.BuildFilterKey(filter));

        return await _cacheService.GetOrCreateAsync(
            cacheKey,
            async token =>
            {
                var forecasts = await GetForecastSnapshotAsync(filter, token);
                var filtered = ApplyForecastFilters(forecasts, filter)
                    .Where(x => x.RecommendedReorderQuantity > 0 || x.Severity is "Critical" or "Warning" or "Info")
                    .ToList();
                return ApplyPaging(filtered, filter);
            },
            new CacheEntryOptionsDto
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5),
                SlidingExpiration = TimeSpan.FromMinutes(2)
            },
            cancellationToken);
    }

    public async Task RefreshForecastAsync(CancellationToken cancellationToken = default)
    {
        await _cacheInvalidationService.InvalidateForecastsAsync(cancellationToken);

        var warmFilter = new ForecastFilterDto();
        await GetSummaryAsync(warmFilter, cancellationToken);
        await GetForecastsAsync(warmFilter, cancellationToken);
        await GetReorderRecommendationsAsync(warmFilter, cancellationToken);

        _logger.LogInformation("Forecast cache refreshed.");
    }

    private async Task<IReadOnlyList<InventoryForecastDto>> BuildForecastsAsync(ForecastFilterDto filter, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var analysisDays = Math.Max(30, _options.AnalysisPeriodDays);
        var analysisStart = now.Date.AddDays(-(analysisDays - 1));
        var last30Start = now.Date.AddDays(-29);
        var prev30Start = now.Date.AddDays(-59);
        var prev60Start = now.Date.AddDays(-89);

        var stockRows = await _context.Stocks
            .AsNoTracking()
            .Where(x => x.Product.IsActive && x.Warehouse.IsActive)
            .GroupBy(x => new
            {
                x.ProductId,
                x.WarehouseId,
                ProductName = x.Product.Name,
                SKU = x.Product.SKU,
                CategoryId = x.Product.CategoryId,
                CategoryName = x.Product.Category.Name,
                CriticalStockLevel = x.Product.CriticalStockLevel,
                WarehouseName = x.Warehouse.Name
            })
            .Select(x => new ForecastSeedRow
            {
                ProductId = x.Key.ProductId,
                ProductName = x.Key.ProductName,
                SKU = x.Key.SKU,
                CategoryId = x.Key.CategoryId,
                CategoryName = x.Key.CategoryName,
                CriticalStockLevel = x.Key.CriticalStockLevel,
                WarehouseId = x.Key.WarehouseId,
                WarehouseName = x.Key.WarehouseName,
                CurrentStock = x.Sum(i => i.Quantity)
            })
            .ToListAsync(cancellationToken);

        var movementRows = await _context.StockMovements
            .AsNoTracking()
            .Where(x => x.MovementDate >= analysisStart && x.MovementDate < now &&
                        (x.MovementType == StockMovementType.Out ||
                         x.MovementType == StockMovementType.DamageOut ||
                         x.MovementType == StockMovementType.ReturnIn))
            .GroupBy(x => new
            {
                x.ProductId,
                x.WarehouseId,
                Day = x.MovementDate.Date,
                ProductName = x.Product.Name,
                SKU = x.Product.SKU,
                CategoryId = x.Product.CategoryId,
                CategoryName = x.Product.Category.Name,
                CriticalStockLevel = x.Product.CriticalStockLevel,
                WarehouseName = x.Warehouse.Name
            })
            .Select(x => new ForecastMovementRow
            {
                ProductId = x.Key.ProductId,
                WarehouseId = x.Key.WarehouseId,
                Day = x.Key.Day,
                ProductName = x.Key.ProductName,
                SKU = x.Key.SKU,
                CategoryId = x.Key.CategoryId,
                CategoryName = x.Key.CategoryName,
                CriticalStockLevel = x.Key.CriticalStockLevel,
                WarehouseName = x.Key.WarehouseName,
                OutQuantity = x.Sum(i => i.MovementType == StockMovementType.Out || i.MovementType == StockMovementType.DamageOut ? i.Quantity : 0),
                ReturnInQuantity = x.Sum(i => i.MovementType == StockMovementType.ReturnIn ? i.Quantity : 0)
            })
            .ToListAsync(cancellationToken);

        var openPurchaseRows = await _context.PurchaseOrderItems
            .AsNoTracking()
            .Where(x => x.PurchaseOrder.Status != PurchaseOrderStatus.Received &&
                        x.PurchaseOrder.Status != PurchaseOrderStatus.Completed &&
                        x.PurchaseOrder.Status != PurchaseOrderStatus.Cancelled)
            .Select(x => new ForecastPurchaseRow
            {
                ProductId = x.ProductId,
                ProductName = x.Product.Name,
                SKU = x.Product.SKU,
                CategoryId = x.Product.CategoryId,
                CategoryName = x.Product.Category.Name,
                CriticalStockLevel = x.Product.CriticalStockLevel,
                WarehouseId = x.PurchaseOrder.WarehouseId,
                WarehouseName = x.PurchaseOrder.Warehouse.Name,
                PurchaseOrderId = x.PurchaseOrderId,
                PurchaseOrderNumber = x.PurchaseOrder.PurchaseOrderNumber,
                OpenQuantity = x.Quantity,
                Status = x.PurchaseOrder.Status,
                OrderDate = x.PurchaseOrder.OrderDate,
                ExpectedDeliveryDate = x.PurchaseOrder.ExpectedDeliveryDate
            })
            .ToListAsync(cancellationToken);

        var builders = new Dictionary<ForecastKey, ForecastBuilder>();

        foreach (var stockRow in stockRows)
        {
            var key = new ForecastKey(stockRow.ProductId, stockRow.WarehouseId);
            var builder = GetBuilder(builders, key);
            builder.ApplyMeta(stockRow.ProductName, stockRow.SKU, stockRow.CategoryId, stockRow.CategoryName, stockRow.CriticalStockLevel, stockRow.WarehouseName);
            builder.CurrentStock = Math.Max(builder.CurrentStock, stockRow.CurrentStock);
        }

        foreach (var movementRow in movementRows)
        {
            var key = new ForecastKey(movementRow.ProductId, movementRow.WarehouseId);
            var builder = GetBuilder(builders, key);
            builder.ApplyMeta(movementRow.ProductName, movementRow.SKU, movementRow.CategoryId, movementRow.CategoryName, movementRow.CriticalStockLevel, movementRow.WarehouseName);
            var netDemand = Math.Max(0m, movementRow.OutQuantity - movementRow.ReturnInQuantity);
            builder.DailyDemand[movementRow.Day] = builder.DailyDemand.GetValueOrDefault(movementRow.Day) + netDemand;
            builder.MovementHistory[movementRow.Day] = builder.MovementHistory.GetValueOrDefault(movementRow.Day) + movementRow.OutQuantity + movementRow.ReturnInQuantity;
        }

        foreach (var purchaseRow in openPurchaseRows)
        {
            var key = new ForecastKey(purchaseRow.ProductId, purchaseRow.WarehouseId);
            var builder = GetBuilder(builders, key);
            builder.ApplyMeta(purchaseRow.ProductName, purchaseRow.SKU, purchaseRow.CategoryId, purchaseRow.CategoryName, purchaseRow.CriticalStockLevel, purchaseRow.WarehouseName);
            builder.OpenPurchaseOrderQuantity += purchaseRow.OpenQuantity;
            builder.OpenPurchaseOrders.Add(new ForecastPurchaseOrderDto
            {
                PurchaseOrderId = purchaseRow.PurchaseOrderId,
                PurchaseOrderNumber = purchaseRow.PurchaseOrderNumber,
                WarehouseName = purchaseRow.WarehouseName,
                OpenQuantity = purchaseRow.OpenQuantity,
                Status = purchaseRow.Status.ToString(),
                OrderDate = purchaseRow.OrderDate,
                ExpectedDeliveryDate = purchaseRow.ExpectedDeliveryDate
            });
        }

        var result = builders.Values
            .Select(builder => CreateForecast(builder, analysisStart, analysisDays, last30Start, prev30Start, prev60Start, now))
            .OrderBy(x => x.ProductName)
            .ThenBy(x => x.WarehouseName)
            .ToList();

        return result;
    }

    private InventoryForecastDto CreateForecast(
        ForecastBuilder builder,
        DateTime analysisStart,
        int analysisDays,
        DateTime last30Start,
        DateTime prev30Start,
        DateTime prev60Start,
        DateTime calculatedAt)
    {
        var normalizedStock = Math.Max(0, builder.CurrentStock);
        var dailySeries = new List<ForecastHistoryPointDto>(analysisDays);
        decimal last30Demand = 0m;
        decimal prev30Demand = 0m;
        decimal prevPrev30Demand = 0m;
        var demandSamples = new List<decimal>(analysisDays);

        for (var offset = 0; offset < analysisDays; offset++)
        {
            var day = analysisStart.AddDays(offset).Date;
            var dailyDemand = builder.DailyDemand.GetValueOrDefault(day);
            var movementQuantity = builder.MovementHistory.GetValueOrDefault(day);
            dailySeries.Add(new ForecastHistoryPointDto
            {
                Date = day,
                DailyDemand = dailyDemand,
                StockQuantity = normalizedStock,
                MovementQuantity = (int)Math.Round(movementQuantity, MidpointRounding.AwayFromZero)
            });
            demandSamples.Add(dailyDemand);

            if (day >= last30Start)
            {
                last30Demand += dailyDemand;
            }
            else if (day >= prev30Start)
            {
                prev30Demand += dailyDemand;
            }
            else if (day >= prev60Start)
            {
                prevPrev30Demand += dailyDemand;
            }
        }

        var daysUntilStockout = CalculateDaysUntilStockout(normalizedStock, last30Demand / 30m, prev30Demand / 30m, prevPrev30Demand / 30m);
        var trend = CalculateTrend(last30Demand / 30m, prev30Demand / 30m);
        var averageDailyDemand = CalculateWeightedAverage(last30Demand / 30m, prev30Demand / 30m, prevPrev30Demand / 30m);
        var volatility = CalculateVolatility(demandSamples, averageDailyDemand);
        var leadTimeDays = Math.Max(1, _options.DefaultLeadTimeDays);
        var safetyStock = CalculateSafetyStock(builder.CriticalStockLevel, averageDailyDemand, leadTimeDays, volatility);
        var reorderPoint = (int)Math.Ceiling(averageDailyDemand * leadTimeDays + safetyStock);
        var targetStock = (int)Math.Ceiling(averageDailyDemand * Math.Max(1, _options.TargetCoverageDays) + safetyStock);
        var recommendedQuantity = Math.Max(0, targetStock - normalizedStock - (int)Math.Ceiling(builder.OpenPurchaseOrderQuantity));
        var confidence = CalculateConfidenceLevel(demandSamples, averageDailyDemand, volatility);
        var severity = CalculateSeverity(daysUntilStockout, recommendedQuantity, averageDailyDemand);
        var explanation = BuildExplanation(builder, averageDailyDemand, leadTimeDays, safetyStock, reorderPoint, recommendedQuantity, builder.OpenPurchaseOrderQuantity, daysUntilStockout, trend, confidence, severity);
        var formulaValues = BuildFormulaValues(
            builder.CategoryId,
            averageDailyDemand,
            leadTimeDays,
            safetyStock,
            reorderPoint,
            recommendedQuantity,
            builder.OpenPurchaseOrderQuantity,
            volatility);

        return new InventoryForecastDto
        {
            ProductId = builder.ProductId,
            ProductName = builder.ProductName,
            Sku = builder.Sku,
            CategoryId = builder.CategoryId,
            CategoryName = builder.CategoryName,
            WarehouseId = builder.WarehouseId,
            WarehouseName = builder.WarehouseName,
            CurrentStock = normalizedStock,
            AverageDailyDemand = decimal.Round(averageDailyDemand, 2),
            ForecastedDaysUntilStockout = decimal.Round(daysUntilStockout, 2),
            RecommendedReorderQuantity = recommendedQuantity,
            SafetyStock = safetyStock,
            ReorderPoint = reorderPoint,
            LeadTimeDays = leadTimeDays,
            DemandTrend = trend,
            ConfidenceLevel = confidence,
            Severity = severity,
            Explanation = explanation,
            CalculatedAt = calculatedAt,
            OpenPurchaseOrderQuantity = builder.OpenPurchaseOrderQuantity,
            History = dailySeries,
            FormulaValues = formulaValues,
            OpenPurchaseOrders = builder.OpenPurchaseOrders
                .OrderByDescending(x => x.OrderDate)
                .ThenBy(x => x.PurchaseOrderNumber)
                .ToList()
        };
    }

    private static IReadOnlyList<InventoryForecastDto> ApplyForecastFilters(IReadOnlyList<InventoryForecastDto> forecasts, ForecastFilterDto filter)
    {
        var query = forecasts.AsEnumerable();

        if (filter.WarehouseId.HasValue)
        {
            query = query.Where(x => x.WarehouseId == filter.WarehouseId.Value);
        }

        if (filter.CategoryId.HasValue)
        {
            query = query.Where(x => x.CategoryId == filter.CategoryId.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var search = filter.Search.Trim();
            query = query.Where(x =>
                x.ProductName.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                x.Sku.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                x.WarehouseName.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(filter.Severity))
        {
            query = query.Where(x => string.Equals(x.Severity, filter.Severity.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(filter.DemandTrend))
        {
            query = query.Where(x => string.Equals(x.DemandTrend, filter.DemandTrend.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        if (filter.StockoutWithinDays.HasValue && filter.StockoutWithinDays.Value > 0)
        {
            var limit = filter.StockoutWithinDays.Value;
            query = query.Where(x => x.Severity != "NoDemand" && x.ForecastedDaysUntilStockout <= limit);
        }

        return query.ToList();
    }

    private static PagedResult<InventoryForecastDto> ApplyPaging(IReadOnlyList<InventoryForecastDto> rows, ForecastFilterDto filter)
    {
        var page = filter.Page <= 0 ? 1 : filter.Page;
        var pageSize = filter.PageSize <= 0 ? 10 : filter.PageSize;
        var totalCount = rows.Count;
        var pagedRows = rows
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        return new PagedResult<InventoryForecastDto>
        {
            Items = pagedRows,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = totalCount == 0 ? 1 : (int)Math.Ceiling(totalCount / (double)pageSize)
        };
    }

    private static ForecastSummaryDto BuildSummary(IReadOnlyList<InventoryForecastDto> forecasts)
    {
        return new ForecastSummaryDto
        {
            TotalAnalyzedProducts = forecasts.Count,
            CriticalProducts = forecasts.Count(x => x.Severity == "Critical"),
            ReorderRecommendedProducts = forecasts.Count(x => x.RecommendedReorderQuantity > 0),
            StockoutWithin7Days = forecasts.Count(x => x.Severity != "NoDemand" && x.ForecastedDaysUntilStockout <= 7),
            StockoutWithin30Days = forecasts.Count(x => x.Severity != "NoDemand" && x.ForecastedDaysUntilStockout <= 30),
            IncreasingDemandProducts = forecasts.Count(x => x.DemandTrend == "Increasing"),
            DecreasingDemandProducts = forecasts.Count(x => x.DemandTrend == "Decreasing"),
            TotalRecommendedPurchaseQuantity = forecasts.Sum(x => x.RecommendedReorderQuantity)
        };
    }

    private static ForecastBuilder GetBuilder(Dictionary<ForecastKey, ForecastBuilder> builders, ForecastKey key)
    {
        if (!builders.TryGetValue(key, out var builder))
        {
            builder = new ForecastBuilder(key.ProductId, key.WarehouseId);
            builders[key] = builder;
        }

        return builder;
    }

    private static ForecastOptionsDto NormalizeOptions(ForecastOptionsDto options)
    {
        options.AnalysisPeriodDays = Math.Max(30, options.AnalysisPeriodDays);
        options.DefaultLeadTimeDays = Math.Max(1, options.DefaultLeadTimeDays);
        options.TargetCoverageDays = Math.Max(1, options.TargetCoverageDays);
        options.MinimumHistoryDays = Math.Max(1, options.MinimumHistoryDays);
        options.TrendTolerancePercent = options.TrendTolerancePercent < 0 ? 0 : options.TrendTolerancePercent;
        options.CriticalStockoutDays = Math.Max(1, options.CriticalStockoutDays);
        options.WarningStockoutDays = Math.Max(options.CriticalStockoutDays, options.WarningStockoutDays);
        return options;
    }

    private static ForecastFilterDto NormalizeFilter(ForecastFilterDto filter)
    {
        return new ForecastFilterDto
        {
            WarehouseId = filter.WarehouseId,
            CategoryId = filter.CategoryId,
            Search = filter.Search?.Trim(),
            Severity = filter.Severity?.Trim(),
            DemandTrend = filter.DemandTrend?.Trim(),
            StockoutWithinDays = filter.StockoutWithinDays,
            Page = filter.Page <= 0 ? 1 : filter.Page,
            PageSize = filter.PageSize <= 0 ? 10 : filter.PageSize,
            SortBy = filter.SortBy?.Trim(),
            SortDirection = filter.SortDirection?.Trim()
        };
    }

    private decimal CalculateWeightedAverage(decimal last30Average, decimal previous30Average, decimal previousPrev30Average)
    {
        var weighted = (last30Average * 0.5m) + (previous30Average * 0.3m) + (previousPrev30Average * 0.2m);
        return decimal.Round(Math.Max(0m, weighted), 4);
    }

    private decimal CalculateDaysUntilStockout(int currentStock, decimal averageDailyDemand, decimal previous30Average, decimal previousPrev30Average)
    {
        if (averageDailyDemand <= 0m)
        {
            return 9999m;
        }

        return Math.Max(0m, currentStock / averageDailyDemand);
    }

    private string CalculateTrend(decimal last30Average, decimal previous30Average)
    {
        if (last30Average <= 0m && previous30Average <= 0m)
        {
            return "InsufficientData";
        }

        var tolerance = 1m + (_options.TrendTolerancePercent / 100m);
        var lowerTolerance = 1m - (_options.TrendTolerancePercent / 100m);

        if (previous30Average <= 0m)
        {
            return last30Average > 0m ? "Increasing" : "InsufficientData";
        }

        if (last30Average >= previous30Average * tolerance)
        {
            return "Increasing";
        }

        if (last30Average <= previous30Average * lowerTolerance)
        {
            return "Decreasing";
        }

        return "Stable";
    }

    private int CalculateSafetyStock(int minimumStockLevel, decimal averageDailyDemand, int leadTimeDays, decimal volatility)
    {
        var demandBuffer = averageDailyDemand * leadTimeDays * 0.5m;
        var volatilityBuffer = volatility * (decimal)Math.Sqrt(leadTimeDays);
        var calculated = (int)Math.Ceiling(demandBuffer + volatilityBuffer);
        return Math.Max(minimumStockLevel, Math.Max(0, calculated));
    }

    private string CalculateConfidenceLevel(IReadOnlyList<decimal> demandSamples, decimal averageDailyDemand, decimal volatility)
    {
        var nonZeroDays = demandSamples.Count(x => x > 0m);
        if (nonZeroDays == 0 || averageDailyDemand <= 0m)
        {
            return "InsufficientData";
        }

        if (nonZeroDays < _options.MinimumHistoryDays / 2)
        {
            return "Low";
        }

        var coeff = averageDailyDemand <= 0m ? decimal.MaxValue : volatility / averageDailyDemand;
        if (coeff <= 0.35m)
        {
            return "High";
        }

        if (coeff <= 0.75m)
        {
            return "Medium";
        }

        return "Low";
    }

    private static decimal CalculateVolatility(IReadOnlyList<decimal> samples, decimal average)
    {
        if (samples.Count == 0)
        {
            return 0m;
        }

        var mean = average;
        var variance = samples.Sum(sample => Math.Pow((double)(sample - mean), 2)) / samples.Count;
        return (decimal)Math.Sqrt(variance);
    }

    private string CalculateSeverity(decimal daysUntilStockout, int recommendedQuantity, decimal averageDailyDemand)
    {
        if (averageDailyDemand <= 0m)
        {
            return "NoDemand";
        }

        if (daysUntilStockout <= _options.CriticalStockoutDays)
        {
            return "Critical";
        }

        if (daysUntilStockout <= _options.WarningStockoutDays)
        {
            return "Warning";
        }

        return recommendedQuantity > 0 ? "Info" : "Healthy";
    }

    private string BuildExplanation(
        ForecastBuilder builder,
        decimal averageDailyDemand,
        int leadTimeDays,
        int safetyStock,
        int reorderPoint,
        int recommendedQuantity,
        decimal openPurchaseOrders,
        decimal daysUntilStockout,
        string trend,
        string confidence,
        string severity)
    {
        var stockoutText = daysUntilStockout >= 9999m ? "aktif talep yok" : $"{decimal.Round(daysUntilStockout, 1).ToString("N1", TrCulture)} gun";
        return
            $"Mevcut stok {builder.CurrentStock:N0}, ortalama gunluk talep {averageDailyDemand:N2}, lead time {leadTimeDays} gun, guvenlik stoku {safetyStock:N0}, reorder point {reorderPoint:N0}, acik satin alma {openPurchaseOrders:N0}, onerilen miktar {recommendedQuantity:N0}, tahmini stok tukenme {stockoutText}, trend {trend}, guven seviyesi {confidence}, risk {severity}.";
    }

    private static IReadOnlyList<ForecastFormulaValueDto> BuildFormulaValues(
        int categoryId,
        decimal averageDailyDemand,
        int leadTimeDays,
        int safetyStock,
        int reorderPoint,
        int recommendedQuantity,
        decimal openPurchaseOrders,
        decimal volatility)
    {
        return
        [
            new ForecastFormulaValueDto { Label = "Ortalama Gunluk Talep", Value = averageDailyDemand.ToString("N2", TrCulture) },
            new ForecastFormulaValueDto { Label = "KategoriId", Value = categoryId.ToString(CultureInfo.InvariantCulture) },
            new ForecastFormulaValueDto { Label = "Lead Time", Value = leadTimeDays.ToString(CultureInfo.InvariantCulture) },
            new ForecastFormulaValueDto { Label = "Guvenlik Stoku", Value = safetyStock.ToString(CultureInfo.InvariantCulture) },
            new ForecastFormulaValueDto { Label = "Reorder Point", Value = reorderPoint.ToString(CultureInfo.InvariantCulture) },
            new ForecastFormulaValueDto { Label = "Onerilen Miktar", Value = recommendedQuantity.ToString(CultureInfo.InvariantCulture) },
            new ForecastFormulaValueDto { Label = "Acik Satin Alma", Value = openPurchaseOrders.ToString("N0", TrCulture) },
            new ForecastFormulaValueDto { Label = "Oynaklik", Value = volatility.ToString("N2", TrCulture) }
        ];
    }

    private sealed class ForecastBuilder
    {
        public ForecastBuilder(int productId, int warehouseId)
        {
            ProductId = productId;
            WarehouseId = warehouseId;
        }

        public int ProductId { get; }
        public int WarehouseId { get; }
        public string ProductName { get; private set; } = string.Empty;
        public string Sku { get; private set; } = string.Empty;
        public int CategoryId { get; private set; }
        public string CategoryName { get; private set; } = string.Empty;
        public int CriticalStockLevel { get; private set; }
        public string WarehouseName { get; private set; } = string.Empty;
        public int CurrentStock { get; set; }
        public decimal OpenPurchaseOrderQuantity { get; set; }
        public Dictionary<DateTime, decimal> DailyDemand { get; } = new();
        public Dictionary<DateTime, decimal> MovementHistory { get; } = new();
        public List<ForecastPurchaseOrderDto> OpenPurchaseOrders { get; } = [];

        public void ApplyMeta(string productName, string sku, int categoryId, string categoryName, int criticalStockLevel, string warehouseName)
        {
            if (string.IsNullOrWhiteSpace(ProductName))
            {
                ProductName = productName;
            }

            if (string.IsNullOrWhiteSpace(Sku))
            {
                Sku = sku;
            }

            if (CategoryId == 0)
            {
                CategoryId = categoryId;
            }

            if (string.IsNullOrWhiteSpace(CategoryName))
            {
                CategoryName = categoryName;
            }

            if (CriticalStockLevel == 0)
            {
                CriticalStockLevel = criticalStockLevel;
            }

            if (string.IsNullOrWhiteSpace(WarehouseName))
            {
                WarehouseName = warehouseName;
            }
        }
    }

    private readonly record struct ForecastKey(int ProductId, int WarehouseId);

    private sealed class ForecastSeedRow
    {
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string SKU { get; set; } = string.Empty;
        public int CategoryId { get; set; }
        public string CategoryName { get; set; } = string.Empty;
        public int CriticalStockLevel { get; set; }
        public int WarehouseId { get; set; }
        public string WarehouseName { get; set; } = string.Empty;
        public int CurrentStock { get; set; }
    }

    private sealed class ForecastMovementRow
    {
        public int ProductId { get; set; }
        public int WarehouseId { get; set; }
        public DateTime Day { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string SKU { get; set; } = string.Empty;
        public int CategoryId { get; set; }
        public string CategoryName { get; set; } = string.Empty;
        public int CriticalStockLevel { get; set; }
        public string WarehouseName { get; set; } = string.Empty;
        public int OutQuantity { get; set; }
        public int ReturnInQuantity { get; set; }
    }

    private sealed class ForecastPurchaseRow
    {
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string SKU { get; set; } = string.Empty;
        public int CategoryId { get; set; }
        public string CategoryName { get; set; } = string.Empty;
        public int CriticalStockLevel { get; set; }
        public int WarehouseId { get; set; }
        public string WarehouseName { get; set; } = string.Empty;
        public int PurchaseOrderId { get; set; }
        public string PurchaseOrderNumber { get; set; } = string.Empty;
        public decimal OpenQuantity { get; set; }
        public PurchaseOrderStatus Status { get; set; }
        public DateTime OrderDate { get; set; }
        public DateTime? ExpectedDeliveryDate { get; set; }
    }
}
