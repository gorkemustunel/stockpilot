using Microsoft.EntityFrameworkCore;
using StockPilot.Application.Audits.Dtos;
using StockPilot.Application.Audits.Services;
using StockPilot.Application.Suppliers.Dtos;
using StockPilot.Application.Suppliers.Services;
using StockPilot.Domain.Entities;
using StockPilot.Infrastructure.Persistence;
using StockPilot.Shared.Constants;
using StockPilot.Shared.Models;

namespace StockPilot.Infrastructure.Services.Suppliers;

public class SupplierService : ISupplierService
{
    private readonly AppDbContext _context;
    private readonly IAuditService _auditService;

    public SupplierService(AppDbContext context, IAuditService auditService)
    {
        _context = context;
        _auditService = auditService;
    }

    public async Task<PagedResult<SupplierListDto>> GetPagedAsync(SupplierFilterDto filter)
    {
        var page = filter.Page <= 0 ? 1 : filter.Page;
        var pageSize = filter.PageSize <= 0 ? 10 : filter.PageSize;

        var query = _context.Suppliers
            .AsNoTracking()
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var searchTerm = filter.SearchTerm.Trim();
            query = query.Where(x =>
                x.CompanyName.Contains(searchTerm) ||
                (x.ContactName != null && x.ContactName.Contains(searchTerm)) ||
                (x.Phone != null && x.Phone.Contains(searchTerm)) ||
                (x.Email != null && x.Email.Contains(searchTerm)) ||
                (x.TaxNumber != null && x.TaxNumber.Contains(searchTerm)));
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
            .Select(x => new SupplierListDto
            {
                Id = x.Id,
                CompanyName = x.CompanyName,
                ContactName = x.ContactName,
                Phone = x.Phone,
                Email = x.Email,
                TaxNumber = x.TaxNumber,
                Address = x.Address,
                IsActive = x.IsActive,
                ProductCount = x.Products.Count,
                CreatedDate = x.CreatedDate,
                UpdatedDate = x.UpdatedDate
            })
            .ToListAsync();

        return new PagedResult<SupplierListDto>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = totalCount == 0 ? 1 : (int)Math.Ceiling(totalCount / (double)pageSize)
        };
    }

    public async Task<PagedResult<SupplierListDto>> GetDeletedPagedAsync(SupplierFilterDto filter)
    {
        var page = filter.Page <= 0 ? 1 : filter.Page;
        var pageSize = filter.PageSize <= 0 ? 10 : filter.PageSize;

        var query = _context.Suppliers
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(x => x.IsDeleted)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var searchTerm = filter.SearchTerm.Trim();
            query = query.Where(x =>
                x.CompanyName.Contains(searchTerm) ||
                (x.ContactName != null && x.ContactName.Contains(searchTerm)) ||
                (x.Phone != null && x.Phone.Contains(searchTerm)) ||
                (x.Email != null && x.Email.Contains(searchTerm)) ||
                (x.TaxNumber != null && x.TaxNumber.Contains(searchTerm)));
        }

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderByDescending(x => x.CreatedDate)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new SupplierListDto
            {
                Id = x.Id,
                CompanyName = x.CompanyName,
                ContactName = x.ContactName,
                Phone = x.Phone,
                Email = x.Email,
                TaxNumber = x.TaxNumber,
                Address = x.Address,
                IsActive = x.IsActive,
                ProductCount = x.Products.Count,
                CreatedDate = x.CreatedDate,
                UpdatedDate = x.UpdatedDate
            })
            .ToListAsync();

        return new PagedResult<SupplierListDto>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = totalCount == 0 ? 1 : (int)Math.Ceiling(totalCount / (double)pageSize)
        };
    }

    public async Task<SupplierDetailDto?> GetDetailAsync(int id)
    {
        return await _context.Suppliers
            .AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new SupplierDetailDto
            {
                Id = x.Id,
                CompanyName = x.CompanyName,
                ContactName = x.ContactName,
                Phone = x.Phone,
                Email = x.Email,
                TaxNumber = x.TaxNumber,
                Address = x.Address,
                IsActive = x.IsActive,
                ProductCount = x.Products.Count,
                CreatedDate = x.CreatedDate,
                UpdatedDate = x.UpdatedDate,
                Products = x.Products
                    .OrderBy(p => p.Name)
                    .Select(p => new SupplierProductSummaryDto
                    {
                        Id = p.Id,
                        SKU = p.SKU,
                        Name = p.Name,
                        Category = p.Category.Name,
                        Brand = p.Brand.Name,
                        SalePrice = p.SalePrice,
                        IsActive = p.IsActive
                    })
                    .ToList()
            })
            .FirstOrDefaultAsync();
    }

    public async Task<OperationResult> CreateAsync(CreateSupplierDto dto)
    {
        var companyName = (dto.CompanyName ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(companyName))
        {
            return OperationResult.Failure("Tedarikci kaydi olusturulamadi.", "Firma adi bos birakilamaz.");
        }

        var alreadyExists = await SupplierNameExistsAsync(companyName);
        if (alreadyExists)
        {
            return OperationResult.Failure("Tedarikci kaydi olusturulamadi.", "Bu isimde bir tedarikci zaten mevcut.");
        }

        var supplier = new Supplier
        {
            CompanyName = companyName,
            ContactName = string.IsNullOrWhiteSpace(dto.ContactName) ? null : dto.ContactName.Trim(),
            Phone = string.IsNullOrWhiteSpace(dto.Phone) ? null : dto.Phone.Trim(),
            Email = string.IsNullOrWhiteSpace(dto.Email) ? null : dto.Email.Trim(),
            TaxNumber = string.IsNullOrWhiteSpace(dto.TaxNumber) ? null : dto.TaxNumber.Trim(),
            Address = string.IsNullOrWhiteSpace(dto.Address) ? null : dto.Address.Trim(),
            IsActive = dto.IsActive,
            CreatedDate = DateTime.UtcNow
        };

        try
        {
            _context.Suppliers.Add(supplier);
            await _context.SaveChangesAsync();
            await _auditService.WriteAsync(new AuditWriteDto
            {
                EntityName = AuditEntities.Supplier,
                EntityId = supplier.Id,
                Action = AuditActions.Create,
                NewValues = BuildSupplierSnapshot(supplier),
                AdditionalData = new { supplier.CompanyName, supplier.ContactName, supplier.Email, supplier.Phone }
            });
        }
        catch (DbUpdateException)
        {
            return OperationResult.Failure("Tedarikci kaydi olusturulamadi.", "Bu isimde bir tedarikci zaten mevcut.");
        }

        return OperationResult.Success("Tedarikci basariyla eklendi.");
    }

    public async Task<SupplierImportSaveResultDto> SaveFromImportAsync(
        ImportSupplierCommandDto dto,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var companyName = (dto.CompanyName ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(companyName))
        {
            return SupplierImportSaveResultDto.Failure(
                "Tedarikci ice aktarma islemi basarisiz.",
                "Firma adi bos birakilamaz.");
        }

        var existingSupplier = await _context.Suppliers
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(x => x.CompanyName.ToUpper() == companyName.ToUpper())
            .Select(x => new
            {
                x.Id,
                x.IsDeleted
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (existingSupplier is not null)
        {
            if (existingSupplier.IsDeleted)
            {
                if (dto.UpdateExisting)
                {
                    return SupplierImportSaveResultDto.Failure(
                        "Tedarikci ice aktarma islemi basarisiz.",
                        "Bu isimde silinmis bir tedarikci mevcut. Once geri alma islemi yapin.");
                }

                return dto.SkipDuplicates
                    ? SupplierImportSaveResultDto.Skipped(existingSupplier.Id, "Ayni isimde silinmis tedarikci kaydi bulundugu icin satir atlandi.")
                    : SupplierImportSaveResultDto.Failure("Tedarikci ice aktarma islemi basarisiz.", "Bu isimde bir tedarikci zaten mevcut.");
            }

            if (!dto.UpdateExisting)
            {
                return dto.SkipDuplicates
                    ? SupplierImportSaveResultDto.Skipped(existingSupplier.Id, "Ayni firma adina sahip tedarikci bulundugu icin satir atlandi.")
                    : SupplierImportSaveResultDto.Failure("Tedarikci ice aktarma islemi basarisiz.", "Bu isimde bir tedarikci zaten mevcut.");
            }

            var existing = await GetForUpdateAsync(existingSupplier.Id);
            if (existing is null)
            {
                return SupplierImportSaveResultDto.Failure(
                    "Tedarikci ice aktarma islemi basarisiz.",
                    "Guncellenecek tedarikci kaydi bulunamadi.");
            }

            var updateResult = await UpdateAsync(new UpdateSupplierDto
            {
                Id = existing.Id,
                CompanyName = companyName,
                ContactName = dto.ContactName,
                Phone = dto.Phone,
                Email = dto.Email,
                TaxNumber = dto.TaxNumber,
                Address = dto.Address,
                IsActive = dto.IsActive
            });

            return updateResult.Succeeded
                ? SupplierImportSaveResultDto.Updated(existing.Id, updateResult.Message)
                : SupplierImportSaveResultDto.Failure(updateResult.Message, updateResult.Errors);
        }

        var createResult = await CreateAsync(new CreateSupplierDto
        {
            CompanyName = companyName,
            ContactName = dto.ContactName,
            Phone = dto.Phone,
            Email = dto.Email,
            TaxNumber = dto.TaxNumber,
            Address = dto.Address,
            IsActive = dto.IsActive
        });

        if (!createResult.Succeeded)
        {
            return SupplierImportSaveResultDto.Failure(createResult.Message, createResult.Errors);
        }

        var supplierId = await _context.Suppliers
            .AsNoTracking()
            .Where(x => x.CompanyName.ToUpper() == companyName.ToUpper())
            .Select(x => (int?)x.Id)
            .FirstOrDefaultAsync(cancellationToken);

        return SupplierImportSaveResultDto.Created(supplierId, createResult.Message);
    }

    public async Task<UpdateSupplierDto?> GetForUpdateAsync(int id)
    {
        return await _context.Suppliers
            .AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new UpdateSupplierDto
            {
                Id = x.Id,
                CompanyName = x.CompanyName,
                ContactName = x.ContactName,
                Phone = x.Phone,
                Email = x.Email,
                TaxNumber = x.TaxNumber,
                Address = x.Address,
                IsActive = x.IsActive
            })
            .FirstOrDefaultAsync();
    }

    public async Task<OperationResult> UpdateAsync(UpdateSupplierDto dto)
    {
        var supplier = await _context.Suppliers.FirstOrDefaultAsync(x => x.Id == dto.Id);
        if (supplier is null)
        {
            return OperationResult.Failure("Tedarikci guncellenemedi.", "Guncellenecek tedarikci kaydi bulunamadi.");
        }

        var companyName = (dto.CompanyName ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(companyName))
        {
            return OperationResult.Failure("Tedarikci guncellenemedi.", "Firma adi bos birakilamaz.");
        }

        var duplicateExists = await SupplierNameExistsAsync(companyName, dto.Id);
        if (duplicateExists)
        {
            return OperationResult.Failure("Tedarikci guncellenemedi.", "Bu isimde bir tedarikci zaten mevcut.");
        }

        var oldValues = BuildSupplierSnapshot(supplier);
        supplier.CompanyName = companyName;
        supplier.ContactName = string.IsNullOrWhiteSpace(dto.ContactName) ? null : dto.ContactName.Trim();
        supplier.Phone = string.IsNullOrWhiteSpace(dto.Phone) ? null : dto.Phone.Trim();
        supplier.Email = string.IsNullOrWhiteSpace(dto.Email) ? null : dto.Email.Trim();
        supplier.TaxNumber = string.IsNullOrWhiteSpace(dto.TaxNumber) ? null : dto.TaxNumber.Trim();
        supplier.Address = string.IsNullOrWhiteSpace(dto.Address) ? null : dto.Address.Trim();
        supplier.IsActive = dto.IsActive;
        supplier.UpdatedDate = DateTime.UtcNow;

        try
        {
            await _context.SaveChangesAsync();
            await _auditService.WriteAsync(new AuditWriteDto
            {
                EntityName = AuditEntities.Supplier,
                EntityId = supplier.Id,
                Action = AuditActions.Update,
                OldValues = oldValues,
                NewValues = BuildSupplierSnapshot(supplier),
                AdditionalData = new { supplier.CompanyName, supplier.ContactName, supplier.Email, supplier.Phone }
            });
        }
        catch (DbUpdateException)
        {
            return OperationResult.Failure("Tedarikci guncellenemedi.", "Bu isimde bir tedarikci zaten mevcut.");
        }

        return OperationResult.Success("Tedarikci basariyla guncellendi.");
    }

    public async Task<OperationResult> SoftDeleteAsync(int id)
    {
        var supplier = await _context.Suppliers.FirstOrDefaultAsync(x => x.Id == id);
        if (supplier is null)
        {
            return OperationResult.Failure("Tedarikci silinemedi.", "Silinecek tedarikci kaydi bulunamadi.");
        }

        var hasActiveProducts = await _context.Products.AnyAsync(x => x.SupplierId == id && x.IsActive);
        if (hasActiveProducts)
        {
            return OperationResult.Failure("Tedarikci silinemedi.", "Bu tedarikciye bagli urunler oldugu icin silinemez.");
        }

        supplier.IsDeleted = true;
        supplier.IsActive = false;
        supplier.UpdatedDate = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        return OperationResult.Success("Tedarikci basariyla silindi.");
    }

    public async Task<OperationResult> RestoreAsync(int id)
    {
        var supplier = await _context.Suppliers
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(x => x.Id == id);

        if (supplier is null)
        {
            return OperationResult.Failure("Tedarikci geri alinamadi.", "Geri alinacak tedarikci kaydi bulunamadi.");
        }

        if (!supplier.IsDeleted)
        {
            return OperationResult.Failure("Tedarikci geri alinamadi.", "Bu tedarikci zaten aktif durumda.");
        }

        var duplicateExists = await SupplierNameExistsAsync(supplier.CompanyName, id);
        if (duplicateExists)
        {
            return OperationResult.Failure("Tedarikci geri alinamadi.", "Ayni isimde aktif bir tedarikci bulundugu icin geri alma islemi yapilamadi.");
        }

        supplier.IsDeleted = false;
        supplier.IsActive = true;
        supplier.UpdatedDate = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        return OperationResult.Success("Tedarikci basariyla geri alindi.");
    }

    private Task<bool> SupplierNameExistsAsync(string companyName, int? excludedId = null)
    {
        var normalizedName = companyName.ToUpper();

        return _context.Suppliers
            .IgnoreQueryFilters()
            .AnyAsync(x => (!excludedId.HasValue || x.Id != excludedId.Value) && x.CompanyName.ToUpper() == normalizedName);
    }

    private static object BuildSupplierSnapshot(Supplier supplier)
    {
        return new
        {
            supplier.CompanyName,
            supplier.ContactName,
            supplier.Phone,
            supplier.Email,
            supplier.TaxNumber,
            supplier.Address,
            supplier.IsActive,
            supplier.IsDeleted,
            supplier.UpdatedDate
        };
    }
}
