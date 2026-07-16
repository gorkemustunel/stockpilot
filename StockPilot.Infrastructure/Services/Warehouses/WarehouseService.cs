using Microsoft.EntityFrameworkCore;
using StockPilot.Application.Audits.Dtos;
using StockPilot.Application.Audits.Services;
using StockPilot.Application.Warehouses.Dtos;
using StockPilot.Application.Warehouses.Services;
using StockPilot.Domain.Entities;
using StockPilot.Infrastructure.Persistence;
using StockPilot.Shared.Constants;
using StockPilot.Shared.Models;

namespace StockPilot.Infrastructure.Services.Warehouses;

public class WarehouseService : IWarehouseService
{
    private readonly AppDbContext _context;
    private readonly IAuditService _auditService;

    public WarehouseService(AppDbContext context, IAuditService auditService)
    {
        _context = context;
        _auditService = auditService;
    }

    public async Task<PagedResult<WarehouseListDto>> GetPagedAsync(WarehouseFilterDto filter)
    {
        var page = filter.Page <= 0 ? 1 : filter.Page;
        var pageSize = filter.PageSize <= 0 ? 10 : filter.PageSize;

        var query = _context.Warehouses
            .AsNoTracking()
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var searchTerm = filter.SearchTerm.Trim();
            query = query.Where(x =>
                x.Name.Contains(searchTerm) ||
                x.Code.Contains(searchTerm) ||
                (x.Address != null && x.Address.Contains(searchTerm)));
        }

        if (filter.IsActive.HasValue)
        {
            query = query.Where(x => x.IsActive == filter.IsActive.Value);
        }

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderByDescending(x => x.CreatedDate)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new WarehouseListDto
            {
                Id = x.Id,
                Name = x.Name,
                Code = x.Code,
                Address = x.Address,
                IsActive = x.IsActive,
                ShelfCount = x.Shelves.Count,
                ProductCount = x.Stocks
                    .Select(stock => stock.ProductId)
                    .Distinct()
                    .Count(),
                TotalStockQuantity = x.Stocks.Sum(stock => (int?)stock.Quantity) ?? 0,
                CreatedDate = x.CreatedDate,
                UpdatedDate = x.UpdatedDate
            })
            .ToListAsync();

        return new PagedResult<WarehouseListDto>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = totalCount == 0 ? 1 : (int)Math.Ceiling(totalCount / (double)pageSize)
        };
    }

    public async Task<OperationResult> CreateAsync(CreateWarehouseDto dto)
    {
        var name = (dto.Name ?? string.Empty).Trim();
        var code = (dto.Code ?? string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(name))
        {
            return OperationResult.Failure("Depo kaydi olusturulamadi.", "Depo adi bos birakilamaz.");
        }

        if (string.IsNullOrWhiteSpace(code))
        {
            return OperationResult.Failure("Depo kaydi olusturulamadi.", "Depo kodu bos birakilamaz.");
        }

        if (await WarehouseCodeExistsAsync(code))
        {
            return OperationResult.Failure("Depo kaydi olusturulamadi.", "Bu depo kodu zaten kullaniliyor.");
        }

        var warehouse = new Warehouse
        {
            Name = name,
            Code = code,
            Address = string.IsNullOrWhiteSpace(dto.Address) ? null : dto.Address.Trim(),
            IsActive = dto.IsActive,
            CreatedDate = DateTime.UtcNow
        };

        try
        {
            _context.Warehouses.Add(warehouse);
            await _context.SaveChangesAsync();
            await _auditService.WriteAsync(new AuditWriteDto
            {
                EntityName = AuditEntities.Warehouse,
                EntityId = warehouse.Id,
                Action = AuditActions.Create,
                NewValues = BuildWarehouseSnapshot(warehouse),
                AdditionalData = new { warehouse.Name, warehouse.Code }
            });
        }
        catch (DbUpdateException)
        {
            return OperationResult.Failure("Depo kaydi olusturulamadi.", "Bu depo kodu zaten kullaniliyor.");
        }

        return OperationResult.Success("Depo basariyla eklendi.");
    }

    public async Task<UpdateWarehouseDto?> GetForUpdateAsync(int id)
    {
        return await _context.Warehouses
            .AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new UpdateWarehouseDto
            {
                Id = x.Id,
                Name = x.Name,
                Code = x.Code,
                Address = x.Address,
                IsActive = x.IsActive
            })
            .FirstOrDefaultAsync();
    }

    public async Task<OperationResult> UpdateAsync(UpdateWarehouseDto dto)
    {
        var warehouse = await _context.Warehouses.FirstOrDefaultAsync(x => x.Id == dto.Id);
        if (warehouse is null)
        {
            return OperationResult.Failure("Depo guncellenemedi.", "Guncellenecek depo kaydi bulunamadi.");
        }

        var name = (dto.Name ?? string.Empty).Trim();
        var code = (dto.Code ?? string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(name))
        {
            return OperationResult.Failure("Depo guncellenemedi.", "Depo adi bos birakilamaz.");
        }

        if (string.IsNullOrWhiteSpace(code))
        {
            return OperationResult.Failure("Depo guncellenemedi.", "Depo kodu bos birakilamaz.");
        }

        if (await WarehouseCodeExistsAsync(code, dto.Id))
        {
            return OperationResult.Failure("Depo guncellenemedi.", "Bu depo kodu zaten kullaniliyor.");
        }

        var oldValues = BuildWarehouseSnapshot(warehouse);
        warehouse.Name = name;
        warehouse.Code = code;
        warehouse.Address = string.IsNullOrWhiteSpace(dto.Address) ? null : dto.Address.Trim();
        warehouse.IsActive = dto.IsActive;
        warehouse.UpdatedDate = DateTime.UtcNow;

        try
        {
            await _context.SaveChangesAsync();
            await _auditService.WriteAsync(new AuditWriteDto
            {
                EntityName = AuditEntities.Warehouse,
                EntityId = warehouse.Id,
                Action = AuditActions.Update,
                OldValues = oldValues,
                NewValues = BuildWarehouseSnapshot(warehouse),
                AdditionalData = new { warehouse.Name, warehouse.Code }
            });
        }
        catch (DbUpdateException)
        {
            return OperationResult.Failure("Depo guncellenemedi.", "Bu depo kodu zaten kullaniliyor.");
        }

        return OperationResult.Success("Depo basariyla guncellendi.");
    }

    public async Task<WarehouseDetailDto?> GetDetailAsync(int id)
    {
        return await _context.Warehouses
            .AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new WarehouseDetailDto
            {
                Id = x.Id,
                Name = x.Name,
                Code = x.Code,
                Address = x.Address,
                IsActive = x.IsActive,
                CreatedDate = x.CreatedDate,
                UpdatedDate = x.UpdatedDate,
                ShelfCount = x.Shelves.Count,
                ProductCount = x.Stocks
                    .Select(stock => stock.ProductId)
                    .Distinct()
                    .Count(),
                TotalStockQuantity = x.Stocks.Sum(stock => (int?)stock.Quantity) ?? 0,
                Shelves = x.Shelves
                    .OrderBy(shelf => shelf.Code)
                    .Select(shelf => new WarehouseShelfSummaryDto
                    {
                        Id = shelf.Id,
                        Code = shelf.Code,
                        Description = shelf.Description,
                        IsActive = shelf.IsActive,
                        StockRecordCount = shelf.Stocks.Count,
                        TotalQuantity = shelf.Stocks.Sum(stock => (int?)stock.Quantity) ?? 0
                    })
                    .ToList(),
                Stocks = x.Stocks
                    .GroupBy(stock => new { stock.ProductId, stock.Product.SKU, stock.Product.Name })
                    .OrderBy(group => group.Key.Name)
                    .Select(group => new WarehouseStockSummaryDto
                    {
                        ProductId = group.Key.ProductId,
                        SKU = group.Key.SKU,
                        ProductName = group.Key.Name,
                        Quantity = group.Sum(stock => stock.Quantity)
                    })
                    .ToList()
            })
            .FirstOrDefaultAsync();
    }

    public async Task<OperationResult> SoftDeleteAsync(int id)
    {
        var warehouse = await _context.Warehouses.FirstOrDefaultAsync(x => x.Id == id);
        if (warehouse is null)
        {
            return OperationResult.Failure("Depo silinemedi.", "Silinecek depo kaydi bulunamadi.");
        }

        if (await _context.Stocks.AnyAsync(x => x.WarehouseId == id))
        {
            return OperationResult.Failure("Depo silinemedi.", "Bu depoda stok kayitlari oldugu icin silinemez.");
        }

        if (await _context.Shelves.AnyAsync(x => x.WarehouseId == id))
        {
            return OperationResult.Failure("Depo silinemedi.", "Bu depoya bagli raflar oldugu icin silinemez.");
        }

        warehouse.IsDeleted = true;
        warehouse.IsActive = false;
        warehouse.UpdatedDate = DateTime.UtcNow;

        await _context.SaveChangesAsync();
        await _auditService.WriteAsync(new AuditWriteDto
        {
            EntityName = AuditEntities.Warehouse,
            EntityId = warehouse.Id,
            Action = AuditActions.Delete,
            OldValues = BuildWarehouseSnapshot(warehouse, isDeletedOverride: false, isActiveOverride: true),
            NewValues = BuildWarehouseSnapshot(warehouse),
            AdditionalData = new { warehouse.Name, warehouse.Code }
        });

        return OperationResult.Success("Depo basariyla silindi.");
    }

    public async Task<PagedResult<WarehouseListDto>> GetDeletedPagedAsync(WarehouseFilterDto filter)
    {
        var page = filter.Page <= 0 ? 1 : filter.Page;
        var pageSize = filter.PageSize <= 0 ? 10 : filter.PageSize;

        var query = _context.Warehouses
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(x => x.IsDeleted)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var searchTerm = filter.SearchTerm.Trim();
            query = query.Where(x =>
                x.Name.Contains(searchTerm) ||
                x.Code.Contains(searchTerm) ||
                (x.Address != null && x.Address.Contains(searchTerm)));
        }

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderByDescending(x => x.UpdatedDate ?? x.CreatedDate)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new WarehouseListDto
            {
                Id = x.Id,
                Name = x.Name,
                Code = x.Code,
                Address = x.Address,
                IsActive = x.IsActive,
                ShelfCount = x.Shelves.Count,
                ProductCount = x.Stocks
                    .Select(stock => stock.ProductId)
                    .Distinct()
                    .Count(),
                TotalStockQuantity = x.Stocks.Sum(stock => (int?)stock.Quantity) ?? 0,
                CreatedDate = x.CreatedDate,
                UpdatedDate = x.UpdatedDate
            })
            .ToListAsync();

        return new PagedResult<WarehouseListDto>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = totalCount == 0 ? 1 : (int)Math.Ceiling(totalCount / (double)pageSize)
        };
    }

    public async Task<OperationResult> RestoreAsync(int id)
    {
        var warehouse = await _context.Warehouses
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(x => x.Id == id);

        if (warehouse is null)
        {
            return OperationResult.Failure("Depo geri alinamadi.", "Geri alinacak depo kaydi bulunamadi.");
        }

        if (!warehouse.IsDeleted)
        {
            return OperationResult.Failure("Depo geri alinamadi.", "Bu depo zaten aktif durumda.");
        }

        if (await WarehouseCodeExistsAsync(warehouse.Code, id, includeDeleted: false))
        {
            return OperationResult.Failure("Depo geri alinamadi.", "Bu depo kodu zaten kullaniliyor.");
        }

        warehouse.IsDeleted = false;
        warehouse.IsActive = true;
        warehouse.UpdatedDate = DateTime.UtcNow;

        await _context.SaveChangesAsync();
        await _auditService.WriteAsync(new AuditWriteDto
        {
            EntityName = AuditEntities.Warehouse,
            EntityId = warehouse.Id,
            Action = AuditActions.Restore,
            OldValues = BuildWarehouseSnapshot(warehouse, isDeletedOverride: true, isActiveOverride: false),
            NewValues = BuildWarehouseSnapshot(warehouse),
            AdditionalData = new { warehouse.Name, warehouse.Code }
        });

        return OperationResult.Success("Depo basariyla geri alindi.");
    }

    private Task<bool> WarehouseCodeExistsAsync(string code, int? excludedId = null, bool includeDeleted = true)
    {
        var normalizedCode = code.ToUpper();

        var query = includeDeleted
            ? _context.Warehouses.IgnoreQueryFilters()
            : _context.Warehouses.AsQueryable();

        return query.AnyAsync(x =>
                (!excludedId.HasValue || x.Id != excludedId.Value) &&
                x.Code.ToUpper() == normalizedCode);
    }

    private static object BuildWarehouseSnapshot(Warehouse warehouse, bool? isDeletedOverride = null, bool? isActiveOverride = null)
    {
        return new
        {
            warehouse.Name,
            warehouse.Code,
            warehouse.Address,
            IsActive = isActiveOverride ?? warehouse.IsActive,
            IsDeleted = isDeletedOverride ?? warehouse.IsDeleted,
            warehouse.UpdatedDate
        };
    }
}
