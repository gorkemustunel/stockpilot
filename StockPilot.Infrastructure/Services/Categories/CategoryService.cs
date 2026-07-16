using Microsoft.EntityFrameworkCore;
using StockPilot.Application.Audits.Dtos;
using StockPilot.Application.Audits.Services;
using StockPilot.Application.Categories.Dtos;
using StockPilot.Application.Categories.Services;
using StockPilot.Domain.Entities;
using StockPilot.Infrastructure.Persistence;
using StockPilot.Shared.Constants;
using StockPilot.Shared.Models;

namespace StockPilot.Infrastructure.Services.Categories;

public class CategoryService : ICategoryService
{
    private readonly AppDbContext _context;
    private readonly IAuditService _auditService;

    public CategoryService(AppDbContext context, IAuditService auditService)
    {
        _context = context;
        _auditService = auditService;
    }

    public async Task<PagedResult<CategoryListDto>> GetPagedAsync(CategoryFilterDto filter)
    {
        var page = filter.Page <= 0 ? 1 : filter.Page;
        var pageSize = filter.PageSize <= 0 ? 10 : filter.PageSize;

        var query = _context.Categories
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
            .Select(x => new CategoryListDto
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

        return new PagedResult<CategoryListDto>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = totalCount == 0 ? 1 : (int)Math.Ceiling(totalCount / (double)pageSize)
        };
    }

    public async Task<PagedResult<CategoryListDto>> GetDeletedPagedAsync(CategoryFilterDto filter)
    {
        var page = filter.Page <= 0 ? 1 : filter.Page;
        var pageSize = filter.PageSize <= 0 ? 10 : filter.PageSize;

        var query = _context.Categories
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
            .Select(x => new CategoryListDto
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

        return new PagedResult<CategoryListDto>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = totalCount == 0 ? 1 : (int)Math.Ceiling(totalCount / (double)pageSize)
        };
    }

    public async Task<CategoryDetailDto?> GetDetailAsync(int id)
    {
        return await _context.Categories
            .AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new CategoryDetailDto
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
                    .Select(p => new ProductSummaryDto
                    {
                        Id = p.Id,
                        SKU = p.SKU,
                        Name = p.Name,
                        Brand = p.Brand.Name,
                        Supplier = p.Supplier.CompanyName,
                        SalePrice = p.SalePrice,
                        IsActive = p.IsActive
                    })
                    .ToList()
            })
            .FirstOrDefaultAsync();
    }

    public async Task<OperationResult> CreateAsync(CreateCategoryDto dto)
    {
        var name = (dto.Name ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            return OperationResult.Failure("Kategori kaydi olusturulamadi.", "Kategori adi bos birakilamaz.");
        }

        var alreadyExists = await CategoryNameExistsAsync(name);

        if (alreadyExists)
        {
            return OperationResult.Failure("Kategori kaydi olusturulamadi.", "Bu isimde bir kategori zaten mevcut.");
        }

        var category = new Category
        {
            Name = name,
            Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim(),
            IsActive = dto.IsActive,
            CreatedDate = DateTime.UtcNow
        };

        try
        {
            _context.Categories.Add(category);
            await _context.SaveChangesAsync();
            await _auditService.WriteAsync(new AuditWriteDto
            {
                EntityName = AuditEntities.Category,
                EntityId = category.Id,
                Action = AuditActions.Create,
                NewValues = BuildCategorySnapshot(category),
                AdditionalData = new { category.Name }
            });
        }
        catch (DbUpdateException)
        {
            return OperationResult.Failure("Kategori kaydi olusturulamadi.", "Bu isimde bir kategori zaten mevcut.");
        }

        return OperationResult.Success("Kategori basariyla eklendi.");
    }

    public async Task<UpdateCategoryDto?> GetForUpdateAsync(int id)
    {
        return await _context.Categories
            .AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new UpdateCategoryDto
            {
                Id = x.Id,
                Name = x.Name,
                Description = x.Description,
                IsActive = x.IsActive
            })
            .FirstOrDefaultAsync();
    }

    public async Task<OperationResult> UpdateAsync(UpdateCategoryDto dto)
    {
        var category = await _context.Categories.FirstOrDefaultAsync(x => x.Id == dto.Id);
        if (category is null)
        {
            return OperationResult.Failure("Kategori guncellenemedi.", "Guncellenecek kategori kaydi bulunamadi.");
        }

        var name = (dto.Name ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            return OperationResult.Failure("Kategori guncellenemedi.", "Kategori adi bos birakilamaz.");
        }

        var duplicateExists = await CategoryNameExistsAsync(name, dto.Id);

        if (duplicateExists)
        {
            return OperationResult.Failure("Kategori guncellenemedi.", "Bu isimde bir kategori zaten mevcut.");
        }

        var oldValues = BuildCategorySnapshot(category);
        category.Name = name;
        category.Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim();
        category.IsActive = dto.IsActive;
        category.UpdatedDate = DateTime.UtcNow;

        try
        {
            await _context.SaveChangesAsync();
            await _auditService.WriteAsync(new AuditWriteDto
            {
                EntityName = AuditEntities.Category,
                EntityId = category.Id,
                Action = AuditActions.Update,
                OldValues = oldValues,
                NewValues = BuildCategorySnapshot(category),
                AdditionalData = new { category.Name }
            });
        }
        catch (DbUpdateException)
        {
            return OperationResult.Failure("Kategori guncellenemedi.", "Bu isimde bir kategori zaten mevcut.");
        }

        return OperationResult.Success("Kategori basariyla guncellendi.");
    }

    public async Task<OperationResult> SoftDeleteAsync(int id)
    {
        var category = await _context.Categories.FirstOrDefaultAsync(x => x.Id == id);
        if (category is null)
        {
            return OperationResult.Failure("Kategori silinemedi.", "Silinecek kategori kaydi bulunamadi.");
        }

        var hasActiveProducts = await _context.Products
            .AnyAsync(x => x.CategoryId == id && x.IsActive);

        if (hasActiveProducts)
        {
            return OperationResult.Failure("Kategori silinemedi.", "Bu kategoriye bagli urunler oldugu icin silinemez.");
        }

        category.IsDeleted = true;
        category.IsActive = false;
        category.UpdatedDate = DateTime.UtcNow;

        await _context.SaveChangesAsync();
        await _auditService.WriteAsync(new AuditWriteDto
        {
            EntityName = AuditEntities.Category,
            EntityId = category.Id,
            Action = AuditActions.Delete,
            OldValues = BuildCategorySnapshot(category, isDeletedOverride: false, isActiveOverride: true),
            NewValues = BuildCategorySnapshot(category),
            AdditionalData = new { category.Name }
        });

        return OperationResult.Success("Kategori basariyla silindi.");
    }

    public async Task<OperationResult> RestoreAsync(int id)
    {
        var category = await _context.Categories
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(x => x.Id == id);

        if (category is null)
        {
            return OperationResult.Failure("Kategori geri alinamadi.", "Geri alinacak kategori kaydi bulunamadi.");
        }

        if (!category.IsDeleted)
        {
            return OperationResult.Failure("Kategori geri alinamadi.", "Bu kategori zaten aktif durumda.");
        }

        var normalizedName = category.Name.ToUpper();
        var duplicateExists = await _context.Categories
            .AnyAsync(x => x.Id != id && x.Name.ToUpper() == normalizedName);

        if (duplicateExists)
        {
            return OperationResult.Failure("Kategori geri alinamadi.", "Ayni isimde aktif bir kategori bulundugu icin geri alma islemi yapilamadi.");
        }

        category.IsDeleted = false;
        category.IsActive = true;
        category.UpdatedDate = DateTime.UtcNow;

        await _context.SaveChangesAsync();
        await _auditService.WriteAsync(new AuditWriteDto
        {
            EntityName = AuditEntities.Category,
            EntityId = category.Id,
            Action = AuditActions.Restore,
            OldValues = BuildCategorySnapshot(category, isDeletedOverride: true, isActiveOverride: false),
            NewValues = BuildCategorySnapshot(category),
            AdditionalData = new { category.Name }
        });

        return OperationResult.Success("Kategori basariyla geri alindi.");
    }

    private Task<bool> CategoryNameExistsAsync(string name, int? excludedId = null)
    {
        var normalizedName = name.ToUpper();

        return _context.Categories
            .IgnoreQueryFilters()
            .AnyAsync(x => (!excludedId.HasValue || x.Id != excludedId.Value) && x.Name.ToUpper() == normalizedName);
    }

    private static object BuildCategorySnapshot(Category category, bool? isDeletedOverride = null, bool? isActiveOverride = null)
    {
        return new
        {
            category.Name,
            category.Description,
            IsActive = isActiveOverride ?? category.IsActive,
            IsDeleted = isDeletedOverride ?? category.IsDeleted,
            category.UpdatedDate
        };
    }
}
