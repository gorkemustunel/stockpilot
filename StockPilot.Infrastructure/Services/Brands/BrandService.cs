using Microsoft.EntityFrameworkCore;
using StockPilot.Application.Brands.Dtos;
using StockPilot.Application.Brands.Services;
using StockPilot.Domain.Entities;
using StockPilot.Infrastructure.Persistence;
using StockPilot.Shared.Models;

namespace StockPilot.Infrastructure.Services.Brands;

public class BrandService : IBrandService
{
    private readonly AppDbContext _context;

    public BrandService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<PagedResult<BrandListDto>> GetPagedAsync(BrandFilterDto filter)
    {
        var page = filter.Page <= 0 ? 1 : filter.Page;
        var pageSize = filter.PageSize <= 0 ? 10 : filter.PageSize;

        var query = _context.Brands
            .AsNoTracking()
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var searchTerm = filter.SearchTerm.Trim();
            query = query.Where(x =>
                x.Name.Contains(searchTerm) ||
                (x.Description != null && x.Description.Contains(searchTerm)));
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
            .Select(x => new BrandListDto
            {
                Id = x.Id,
                Name = x.Name,
                Description = x.Description,
                IsActive = x.IsActive,
                ProductCount = x.Products.Count,
                CreatedDate = x.CreatedDate,
                UpdatedDate = x.UpdatedDate
            })
            .ToListAsync();

        return new PagedResult<BrandListDto>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = totalCount == 0 ? 1 : (int)Math.Ceiling(totalCount / (double)pageSize)
        };
    }

    public async Task<PagedResult<BrandListDto>> GetDeletedPagedAsync(BrandFilterDto filter)
    {
        var page = filter.Page <= 0 ? 1 : filter.Page;
        var pageSize = filter.PageSize <= 0 ? 10 : filter.PageSize;

        var query = _context.Brands
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(x => x.IsDeleted)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var searchTerm = filter.SearchTerm.Trim();
            query = query.Where(x =>
                x.Name.Contains(searchTerm) ||
                (x.Description != null && x.Description.Contains(searchTerm)));
        }

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderByDescending(x => x.CreatedDate)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new BrandListDto
            {
                Id = x.Id,
                Name = x.Name,
                Description = x.Description,
                IsActive = x.IsActive,
                ProductCount = x.Products.Count,
                CreatedDate = x.CreatedDate,
                UpdatedDate = x.UpdatedDate
            })
            .ToListAsync();

        return new PagedResult<BrandListDto>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = totalCount == 0 ? 1 : (int)Math.Ceiling(totalCount / (double)pageSize)
        };
    }

    public async Task<BrandDetailDto?> GetDetailAsync(int id)
    {
        return await _context.Brands
            .AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new BrandDetailDto
            {
                Id = x.Id,
                Name = x.Name,
                Description = x.Description,
                IsActive = x.IsActive,
                CreatedDate = x.CreatedDate,
                UpdatedDate = x.UpdatedDate,
                ProductCount = x.Products.Count,
                Products = x.Products
                    .OrderBy(p => p.Name)
                    .Select(p => new BrandProductSummaryDto
                    {
                        Id = p.Id,
                        SKU = p.SKU,
                        Name = p.Name,
                        Category = p.Category.Name,
                        Supplier = p.Supplier.CompanyName,
                        SalePrice = p.SalePrice,
                        IsActive = p.IsActive
                    })
                    .ToList()
            })
            .FirstOrDefaultAsync();
    }

    public async Task<OperationResult> CreateAsync(CreateBrandDto dto)
    {
        var name = (dto.Name ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            return OperationResult.Failure("Marka kaydi olusturulamadi.", "Marka adi bos birakilamaz.");
        }

        var alreadyExists = await BrandNameExistsAsync(name);

        if (alreadyExists)
        {
            return OperationResult.Failure("Marka kaydi olusturulamadi.", "Bu isimde bir marka zaten mevcut.");
        }

        var brand = new Brand
        {
            Name = name,
            Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim(),
            IsActive = dto.IsActive,
            CreatedDate = DateTime.UtcNow
        };

        try
        {
            _context.Brands.Add(brand);
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return OperationResult.Failure("Marka kaydi olusturulamadi.", "Bu isimde bir marka zaten mevcut.");
        }

        return OperationResult.Success("Marka basariyla eklendi.");
    }

    public async Task<UpdateBrandDto?> GetForUpdateAsync(int id)
    {
        return await _context.Brands
            .AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new UpdateBrandDto
            {
                Id = x.Id,
                Name = x.Name,
                Description = x.Description,
                IsActive = x.IsActive
            })
            .FirstOrDefaultAsync();
    }

    public async Task<OperationResult> UpdateAsync(UpdateBrandDto dto)
    {
        var brand = await _context.Brands.FirstOrDefaultAsync(x => x.Id == dto.Id);
        if (brand is null)
        {
            return OperationResult.Failure("Marka guncellenemedi.", "Guncellenecek marka kaydi bulunamadi.");
        }

        var name = (dto.Name ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            return OperationResult.Failure("Marka guncellenemedi.", "Marka adi bos birakilamaz.");
        }

        var duplicateExists = await BrandNameExistsAsync(name, dto.Id);

        if (duplicateExists)
        {
            return OperationResult.Failure("Marka guncellenemedi.", "Bu isimde bir marka zaten mevcut.");
        }

        brand.Name = name;
        brand.Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim();
        brand.IsActive = dto.IsActive;
        brand.UpdatedDate = DateTime.UtcNow;

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return OperationResult.Failure("Marka guncellenemedi.", "Bu isimde bir marka zaten mevcut.");
        }

        return OperationResult.Success("Marka basariyla guncellendi.");
    }

    public async Task<OperationResult> SoftDeleteAsync(int id)
    {
        var brand = await _context.Brands.FirstOrDefaultAsync(x => x.Id == id);
        if (brand is null)
        {
            return OperationResult.Failure("Marka silinemedi.", "Silinecek marka kaydi bulunamadi.");
        }

        var hasActiveProducts = await _context.Products.AnyAsync(x => x.BrandId == id && x.IsActive);
        if (hasActiveProducts)
        {
            return OperationResult.Failure("Marka silinemedi.", "Bu markaya bagli urunler oldugu icin silinemez.");
        }

        brand.IsDeleted = true;
        brand.IsActive = false;
        brand.UpdatedDate = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        return OperationResult.Success("Marka basariyla silindi.");
    }

    public async Task<OperationResult> RestoreAsync(int id)
    {
        var brand = await _context.Brands
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(x => x.Id == id);

        if (brand is null)
        {
            return OperationResult.Failure("Marka geri alinamadi.", "Geri alinacak marka kaydi bulunamadi.");
        }

        if (!brand.IsDeleted)
        {
            return OperationResult.Failure("Marka geri alinamadi.", "Bu marka zaten aktif durumda.");
        }

        var normalizedName = brand.Name.ToUpper();
        var duplicateExists = await _context.Brands.AnyAsync(x => x.Id != id && x.Name.ToUpper() == normalizedName);

        if (duplicateExists)
        {
            return OperationResult.Failure("Marka geri alinamadi.", "Ayni isimde aktif bir marka bulundugu icin geri alma islemi yapilamadi.");
        }

        brand.IsDeleted = false;
        brand.IsActive = true;
        brand.UpdatedDate = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        return OperationResult.Success("Marka basariyla geri alindi.");
    }

    private Task<bool> BrandNameExistsAsync(string name, int? excludedId = null)
    {
        var normalizedName = name.ToUpper();

        return _context.Brands
            .IgnoreQueryFilters()
            .AnyAsync(x => (!excludedId.HasValue || x.Id != excludedId.Value) && x.Name.ToUpper() == normalizedName);
    }
}
