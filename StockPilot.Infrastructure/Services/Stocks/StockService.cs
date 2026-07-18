using Microsoft.EntityFrameworkCore;
using StockPilot.Application.Common.Models;
using StockPilot.Application.Common.Services;
using StockPilot.Application.Stocks.Dtos;
using StockPilot.Application.Stocks.Services;
using StockPilot.Infrastructure.Persistence;
using StockPilot.Shared.Helpers;
using StockPilot.Shared.Models;

namespace StockPilot.Infrastructure.Services.Stocks;

public class StockService : IStockService
{
    private const string AdjustmentMetadataPrefix = "[ADJMETA:";
    private readonly AppDbContext _context;
    private readonly ICacheService _cacheService;

    public StockService(AppDbContext context, ICacheService cacheService)
    {
        _context = context;
        _cacheService = cacheService;
    }

    public async Task<PagedResult<StockListDto>> GetPagedAsync(StockFilterDto filter)
    {
        var page = filter.Page <= 0 ? 1 : filter.Page;
        var pageSize = filter.PageSize <= 0 ? 10 : filter.PageSize;
        var cacheKey = CacheKeyHelper.StockListKey(page, CacheKeyHelper.BuildFilterKey(filter));

        return await _cacheService.GetOrCreateAsync(
            cacheKey,
            async _ =>
            {
                var query = _context.Stocks
                    .AsNoTracking()
                    .Include(x => x.Product)
                    .Include(x => x.Warehouse)
                    .AsQueryable();

                if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
                {
                    var searchTerm = filter.SearchTerm.Trim();
                    query = query.Where(x =>
                        x.Product.SKU.Contains(searchTerm) ||
                        x.Product.Name.Contains(searchTerm));
                }

                if (filter.WarehouseId.HasValue)
                {
                    query = query.Where(x => x.WarehouseId == filter.WarehouseId.Value);
                }

                if (filter.IsCritical.HasValue)
                {
                    query = filter.IsCritical.Value
                        ? query.Where(x => x.Quantity <= x.Product.CriticalStockLevel)
                        : query.Where(x => x.Quantity > x.Product.CriticalStockLevel);
                }

                var totalCount = await query.CountAsync();

                var items = await query
                    .OrderByDescending(x => x.UpdatedDate ?? x.CreatedDate)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .Select(x => new StockListDto
                    {
                        Id = x.Id,
                        ProductId = x.ProductId,
                        SKU = x.Product.SKU,
                        ProductName = x.Product.Name,
                        WarehouseId = x.WarehouseId,
                        WarehouseName = x.Warehouse.Name,
                        Quantity = x.Quantity,
                        CriticalStockLevel = x.Product.CriticalStockLevel,
                        IsCritical = x.Quantity <= x.Product.CriticalStockLevel,
                        UpdatedDate = x.UpdatedDate
                    })
                    .ToListAsync();

                return new PagedResult<StockListDto>
                {
                    Items = items,
                    Page = page,
                    PageSize = pageSize,
                    TotalCount = totalCount,
                    TotalPages = totalCount == 0 ? 1 : (int)Math.Ceiling(totalCount / (double)pageSize)
                };
            },
            new CacheEntryOptionsDto
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5),
                SlidingExpiration = TimeSpan.FromMinutes(2)
            });
    }

    public async Task<StockDetailDto?> GetDetailAsync(int id)
    {
        return await _context.Stocks
            .AsNoTracking()
            .Include(x => x.Product)
                .ThenInclude(x => x.Category)
            .Include(x => x.Product)
                .ThenInclude(x => x.Brand)
            .Include(x => x.Warehouse)
            .Where(x => x.Id == id)
            .Select(x => new StockDetailDto
            {
                Id = x.Id,
                ProductId = x.ProductId,
                SKU = x.Product.SKU,
                ProductName = x.Product.Name,
                CategoryName = x.Product.Category.Name,
                BrandName = x.Product.Brand.Name,
                WarehouseId = x.WarehouseId,
                WarehouseName = x.Warehouse.Name,
                Quantity = x.Quantity,
                CriticalStockLevel = x.Product.CriticalStockLevel,
                IsCritical = x.Quantity <= x.Product.CriticalStockLevel,
                CreatedDate = x.CreatedDate,
                UpdatedDate = x.UpdatedDate,
                RecentMovements = _context.StockMovements
                    .AsNoTracking()
                    .Where(m => m.ProductId == x.ProductId && m.WarehouseId == x.WarehouseId)
                    .OrderByDescending(m => m.MovementDate)
                    .Take(10)
                    .Select(m => new StockMovementPreviewDto
                    {
                        MovementType = m.MovementType.ToString(),
                        Quantity = m.Quantity,
                        Description = StripAdjustmentMetadata(m.Description),
                        ReferenceNo = m.ReferenceNo,
                        MovementDate = m.MovementDate
                    })
                    .ToList()
            })
            .FirstOrDefaultAsync();
    }

    private static string? StripAdjustmentMetadata(string? description)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            return description;
        }

        var lines = description
            .Split([Environment.NewLine], StringSplitOptions.None)
            .Where(x => !x.StartsWith(AdjustmentMetadataPrefix, StringComparison.Ordinal))
            .ToArray();

        var result = string.Join(Environment.NewLine, lines).Trim();
        return string.IsNullOrWhiteSpace(result) ? null : result;
    }
}
