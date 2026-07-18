using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using StockPilot.Application.Common.Models;
using StockPilot.Application.Common.Services;
using StockPilot.Application.Audits.Dtos;
using StockPilot.Application.Audits.Services;
using StockPilot.Application.Products.Dtos;
using StockPilot.Application.Products.Services;
using StockPilot.Domain.Entities;
using StockPilot.Infrastructure.Persistence;
using StockPilot.Infrastructure.Services.Common;
using StockPilot.Shared.Constants;
using StockPilot.Shared.Helpers;
using StockPilot.Shared.Models;

namespace StockPilot.Infrastructure.Services.Products;

public class ProductService : IProductService
{
    private readonly AppDbContext _context;
    private readonly IAuditService _auditService;
    private readonly ICacheService _cacheService;
    private readonly ICacheInvalidationService _cacheInvalidationService;

    public ProductService(
        AppDbContext context,
        IAuditService auditService,
        ICacheService? cacheService = null,
        ICacheInvalidationService? cacheInvalidationService = null)
    {
        _context = context;
        _auditService = auditService;
        _cacheService = cacheService ?? NullCacheService.Instance;
        _cacheInvalidationService = cacheInvalidationService ?? NullCacheInvalidationService.Instance;
    }

    public async Task<PagedResult<ProductListDto>> GetPagedAsync(ProductFilterDto filter)
    {
        var page = filter.Page <= 0 ? 1 : filter.Page;
        var pageSize = filter.PageSize <= 0 ? 10 : filter.PageSize;
        var cacheKey = CacheKeyHelper.ProductsListKey(page, CacheKeyHelper.BuildFilterKey(filter));

        return await _cacheService.GetOrCreateAsync(
            cacheKey,
            async _ =>
            {
                var query = _context.Products
                    .AsNoTracking()
                    .Include(x => x.Category)
                    .Include(x => x.Brand)
                    .Include(x => x.Supplier)
                    .AsQueryable();

                if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
                {
                    var searchTerm = filter.SearchTerm.Trim();
                    query = query.Where(x =>
                        x.SKU.Contains(searchTerm) ||
                        (x.Barcode != null && x.Barcode.Contains(searchTerm)) ||
                        x.Name.Contains(searchTerm));
                }

                if (filter.CategoryId.HasValue)
                {
                    query = query.Where(x => x.CategoryId == filter.CategoryId.Value);
                }

                if (filter.BrandId.HasValue)
                {
                    query = query.Where(x => x.BrandId == filter.BrandId.Value);
                }

                if (filter.SupplierId.HasValue)
                {
                    query = query.Where(x => x.SupplierId == filter.SupplierId.Value);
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
                    .Select(x => new ProductListDto
                    {
                        Id = x.Id,
                        SKU = x.SKU,
                        Barcode = x.Barcode,
                        Name = x.Name,
                        CategoryName = x.Category.Name,
                        BrandName = x.Brand.Name,
                        SupplierName = x.Supplier.CompanyName,
                        SalePrice = x.SalePrice,
                        PurchasePrice = x.PurchasePrice,
                        VatRate = x.VatRate,
                        CriticalStockLevel = x.CriticalStockLevel,
                        IsActive = x.IsActive,
                        CreatedDate = x.CreatedDate,
                        UpdatedDate = x.UpdatedDate
                    })
                    .ToListAsync();

                return new PagedResult<ProductListDto>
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
        },
            cancellationToken: default);
    }

    public async Task<OperationResult> CreateAsync(CreateProductDto dto)
    {
        var name = (dto.Name ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            return OperationResult.Failure("Urun kaydi olusturulamadi.", "Urun adi bos birakilamaz.");
        }

        var errors = await ValidateLookupReferencesAsync(dto.CategoryId, dto.BrandId, dto.SupplierId);
        if (errors.Count > 0)
        {
            return OperationResult.Failure("Urun kaydi olusturulamadi.", errors);
        }

        var sku = string.IsNullOrWhiteSpace(dto.SKU) ? await GenerateSkuAsync(dto.CategoryId) : dto.SKU.Trim();
        if (await ProductSkuExistsAsync(sku))
        {
            return OperationResult.Failure("Urun kaydi olusturulamadi.", "Ayni SKU degerine sahip bir urun zaten bulunuyor.");
        }

        var barcode = string.IsNullOrWhiteSpace(dto.Barcode) ? await GenerateBarcodeAsync() : dto.Barcode.Trim();
        if (await ProductBarcodeExistsAsync(barcode))
        {
            return OperationResult.Failure("Urun kaydi olusturulamadi.", "Bu barkod numarasina sahip baska bir urun zaten bulunuyor.");
        }

        var product = new Product
        {
            SKU = sku,
            Barcode = barcode,
            Name = name,
            Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim(),
            CategoryId = dto.CategoryId,
            BrandId = dto.BrandId,
            SupplierId = dto.SupplierId,
            PurchasePrice = dto.PurchasePrice,
            SalePrice = dto.SalePrice,
            VatRate = dto.VatRate,
            CriticalStockLevel = dto.CriticalStockLevel,
            IsActive = dto.IsActive,
            CreatedDate = DateTime.UtcNow
        };

        try
        {
            _context.Products.Add(product);
            await _context.SaveChangesAsync();
            await _auditService.WriteAsync(new AuditWriteDto
            {
                EntityName = AuditEntities.Product,
                EntityId = product.Id,
                Action = AuditActions.Create,
                NewValues = BuildProductSnapshot(product),
                AdditionalData = BuildProductMetadata(product)
            });
            await _cacheInvalidationService.InvalidateProductsAsync();
            await _cacheInvalidationService.InvalidateInventoryAsync();
            await _cacheInvalidationService.InvalidateDashboardAsync();
            await _cacheInvalidationService.InvalidateReportsAsync();
            await _cacheInvalidationService.InvalidateForecastsAsync();
        }
        catch (DbUpdateException)
        {
            if (await ProductSkuExistsAsync(sku))
            {
                return OperationResult.Failure("Urun kaydi olusturulamadi.", "Ayni SKU degerine sahip bir urun zaten bulunuyor.");
            }

            if (await ProductBarcodeExistsAsync(barcode))
            {
                return OperationResult.Failure("Urun kaydi olusturulamadi.", "Bu barkod numarasina sahip baska bir urun zaten bulunuyor.");
            }

            return OperationResult.Failure("Urun kaydi olusturulamadi.", "Urun kaydi sirasinda benzersiz kod uretilirken bir cakisiklik olustu.");
        }

        return OperationResult.Success("Urun basariyla eklendi.");
    }

    public async Task<ProductImportSaveResultDto> ImportAsync(ImportProductCommandDto dto)
    {
        if (dto.ExistingProductId.HasValue)
        {
            var existing = await GetForUpdateAsync(dto.ExistingProductId.Value);
            if (existing is null)
            {
                return ProductImportSaveResultDto.Failure(
                    "Urun ice aktarma islemi basarisiz.",
                    "Guncellenecek mevcut urun kaydi bulunamadi.");
            }

            var updateResult = await UpdateAsync(new UpdateProductDto
            {
                Id = existing.Id,
                SKU = string.IsNullOrWhiteSpace(dto.SKU) ? existing.SKU : dto.SKU.Trim(),
                Barcode = dto.Barcode is null
                    ? existing.Barcode
                    : string.IsNullOrWhiteSpace(dto.Barcode)
                        ? null
                        : dto.Barcode.Trim(),
                Name = dto.Name,
                Description = dto.Description,
                CategoryId = dto.CategoryId,
                BrandId = dto.BrandId,
                SupplierId = dto.SupplierId,
                PurchasePrice = dto.PurchasePrice,
                SalePrice = dto.SalePrice,
                VatRate = dto.VatRate,
                CriticalStockLevel = dto.CriticalStockLevel,
                IsActive = dto.IsActive
            });

            return updateResult.Succeeded
                ? ProductImportSaveResultDto.Success(updateResult.Message, isUpdated: true)
                : ProductImportSaveResultDto.Failure(updateResult.Message, updateResult.Errors);
        }

        var createResult = await CreateAsync(new CreateProductDto
        {
            SKU = dto.SKU,
            Barcode = dto.Barcode,
            Name = dto.Name,
            Description = dto.Description,
            CategoryId = dto.CategoryId,
            BrandId = dto.BrandId,
            SupplierId = dto.SupplierId,
            PurchasePrice = dto.PurchasePrice,
            SalePrice = dto.SalePrice,
            VatRate = dto.VatRate,
            CriticalStockLevel = dto.CriticalStockLevel,
            IsActive = dto.IsActive
        });

        return createResult.Succeeded
            ? ProductImportSaveResultDto.Success(createResult.Message, isUpdated: false)
            : ProductImportSaveResultDto.Failure(createResult.Message, createResult.Errors);
    }

    public async Task<UpdateProductDto?> GetForUpdateAsync(int id)
    {
        return await _context.Products
            .AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new UpdateProductDto
            {
                Id = x.Id,
                RowVersion = x.RowVersion,
                SKU = x.SKU,
                Barcode = x.Barcode,
                Name = x.Name,
                Description = x.Description,
                CategoryId = x.CategoryId,
                BrandId = x.BrandId,
                SupplierId = x.SupplierId,
                PurchasePrice = x.PurchasePrice,
                SalePrice = x.SalePrice,
                VatRate = x.VatRate,
                CriticalStockLevel = x.CriticalStockLevel,
                IsActive = x.IsActive
            })
            .FirstOrDefaultAsync();
    }

    public async Task<OperationResult> UpdateAsync(UpdateProductDto dto)
    {
        var product = await _context.Products.FirstOrDefaultAsync(x => x.Id == dto.Id);
        if (product is null)
        {
            return OperationResult.Failure("Urun guncellenemedi.", "Guncellenecek urun kaydi bulunamadi.");
        }

        var sku = (dto.SKU ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(sku))
        {
            return OperationResult.Failure("Urun guncellenemedi.", "SKU alani bos birakilamaz.");
        }

        var barcode = string.IsNullOrWhiteSpace(dto.Barcode) ? null : dto.Barcode.Trim();
        var name = (dto.Name ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            return OperationResult.Failure("Urun guncellenemedi.", "Urun adi bos birakilamaz.");
        }

        if (await ProductSkuExistsAsync(sku, dto.Id))
        {
            return OperationResult.Failure("Urun guncellenemedi.", "Bu SKU zaten baska bir urunde kullaniliyor.");
        }

        if (!string.IsNullOrWhiteSpace(barcode) && await ProductBarcodeExistsAsync(barcode, dto.Id))
        {
            return OperationResult.Failure("Urun guncellenemedi.", "Bu barkod zaten baska bir urunde kullaniliyor.");
        }

        var relationErrors = await ValidateLookupReferencesAsync(dto.CategoryId, dto.BrandId, dto.SupplierId);
        if (relationErrors.Count > 0)
        {
            return OperationResult.Failure("Urun guncellenemedi.", relationErrors);
        }

        var oldValues = BuildProductSnapshot(product);
        product.SKU = sku;
        product.Barcode = barcode;
        product.Name = name;
        product.Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim();
        product.CategoryId = dto.CategoryId;
        product.BrandId = dto.BrandId;
        product.SupplierId = dto.SupplierId;
        product.PurchasePrice = dto.PurchasePrice;
        product.SalePrice = dto.SalePrice;
        product.VatRate = dto.VatRate;
        product.CriticalStockLevel = dto.CriticalStockLevel;
        product.IsActive = dto.IsActive;
        product.UpdatedDate = DateTime.UtcNow;
        if (dto.RowVersion is { Length: > 0 })
        {
            _context.Entry(product).Property(x => x.RowVersion).OriginalValue = dto.RowVersion;
        }

        try
        {
            await _context.SaveChangesAsync();
            await _auditService.WriteAsync(new AuditWriteDto
            {
                EntityName = AuditEntities.Product,
                EntityId = product.Id,
                Action = AuditActions.Update,
                OldValues = oldValues,
                NewValues = BuildProductSnapshot(product),
                AdditionalData = BuildProductMetadata(product)
            });
            await _cacheInvalidationService.InvalidateProductsAsync();
            await _cacheInvalidationService.InvalidateInventoryAsync();
            await _cacheInvalidationService.InvalidateDashboardAsync();
            await _cacheInvalidationService.InvalidateReportsAsync();
            await _cacheInvalidationService.InvalidateForecastsAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            _context.ChangeTracker.Clear();
            return OperationResult.Failure(
                "Urun guncellenemedi.",
                "Bu kayit baska bir kullanici tarafindan guncellendi. Sayfayi yenileyip tekrar deneyin.");
        }
        catch (DbUpdateException)
        {
            if (await ProductSkuExistsAsync(sku, dto.Id))
            {
                return OperationResult.Failure("Urun guncellenemedi.", "Bu SKU zaten baska bir urunde kullaniliyor.");
            }

            if (!string.IsNullOrWhiteSpace(barcode) && await ProductBarcodeExistsAsync(barcode, dto.Id))
            {
                return OperationResult.Failure("Urun guncellenemedi.", "Bu barkod zaten baska bir urunde kullaniliyor.");
            }

            return OperationResult.Failure("Urun guncellenemedi.", "Bu urun bilgileri baska bir kayitla cakisiyor.");
        }

        return OperationResult.Success("Urun basariyla guncellendi.");
    }

    public async Task<ProductDetailDto?> GetDetailAsync(int id)
    {
        var detail = await _context.Products
            .AsNoTracking()
            .Include(x => x.Category)
            .Include(x => x.Brand)
            .Include(x => x.Supplier)
            .Where(x => x.Id == id)
            .Select(x => new ProductDetailDto
            {
                Id = x.Id,
                RowVersion = x.RowVersion,
                SKU = x.SKU,
                Barcode = x.Barcode,
                Name = x.Name,
                Description = x.Description,
                CategoryName = x.Category.Name,
                BrandName = x.Brand.Name,
                SupplierName = x.Supplier.CompanyName,
                PurchasePrice = x.PurchasePrice,
                SalePrice = x.SalePrice,
                VatRate = x.VatRate,
                CriticalStockLevel = x.CriticalStockLevel,
                IsActive = x.IsActive,
                CreatedDate = x.CreatedDate,
                UpdatedDate = x.UpdatedDate,
                ProfitAmount = x.SalePrice - x.PurchasePrice,
                ProfitRate = x.PurchasePrice == 0 ? 0 : ((x.SalePrice - x.PurchasePrice) / x.PurchasePrice) * 100,
                PriceWithVat = x.SalePrice * (1 + (x.VatRate / 100))
            })
            .FirstOrDefaultAsync();

        if (detail is not null)
        {
            detail.Timeline = await _auditService.GetEntityTimelineAsync(AuditEntities.Product, id);
        }

        return detail;
    }

    public async Task<OperationResult> SoftDeleteAsync(int id)
    {
        var product = await _context.Products.FirstOrDefaultAsync(x => x.Id == id);
        if (product is null)
        {
            return OperationResult.Failure("Urun silinemedi.", "Silinecek urun kaydi bulunamadi.");
        }

        var hasStockRecords = await _context.Stocks.AnyAsync(x => x.ProductId == id);
        if (hasStockRecords)
        {
            return OperationResult.Failure("Urun silinemedi.", "Bu urune ait stok kaydi bulundugu icin silinemez.");
        }

        var hasOrderItems = await _context.OrderItems.AnyAsync(x => x.ProductId == id);
        if (hasOrderItems)
        {
            return OperationResult.Failure("Urun silinemedi.", "Bu urun siparislerde kullanildigi icin silinemez.");
        }

        var hasReturns = await _context.Returns.AnyAsync(x => x.ProductId == id);
        if (hasReturns)
        {
            return OperationResult.Failure("Urun silinemedi.", "Bu urun iade kayitlarinda kullanildigi icin silinemez.");
        }

        product.IsDeleted = true;
        product.IsActive = false;
        product.UpdatedDate = DateTime.UtcNow;

        await _context.SaveChangesAsync();
        await _auditService.WriteAsync(new AuditWriteDto
        {
            EntityName = AuditEntities.Product,
            EntityId = product.Id,
            Action = AuditActions.Delete,
            OldValues = BuildProductSnapshot(product, isDeletedOverride: false, isActiveOverride: true),
            NewValues = BuildProductSnapshot(product),
            AdditionalData = BuildProductMetadata(product)
        });
        await _cacheInvalidationService.InvalidateProductsAsync();
        await _cacheInvalidationService.InvalidateInventoryAsync();
        await _cacheInvalidationService.InvalidateDashboardAsync();
        await _cacheInvalidationService.InvalidateReportsAsync();
        await _cacheInvalidationService.InvalidateForecastsAsync();

        return OperationResult.Success("Urun basariyla silindi.");
    }

    public async Task<PagedResult<ProductListDto>> GetDeletedPagedAsync(ProductFilterDto filter)
    {
        var page = filter.Page <= 0 ? 1 : filter.Page;
        var pageSize = filter.PageSize <= 0 ? 10 : filter.PageSize;

        var query = _context.Products
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Include(x => x.Category)
            .Include(x => x.Brand)
            .Include(x => x.Supplier)
            .Where(x => x.IsDeleted)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var searchTerm = filter.SearchTerm.Trim();
            query = query.Where(x =>
                x.SKU.Contains(searchTerm) ||
                (x.Barcode != null && x.Barcode.Contains(searchTerm)) ||
                x.Name.Contains(searchTerm));
        }

        if (filter.CategoryId.HasValue)
        {
            query = query.Where(x => x.CategoryId == filter.CategoryId.Value);
        }

        if (filter.BrandId.HasValue)
        {
            query = query.Where(x => x.BrandId == filter.BrandId.Value);
        }

        if (filter.SupplierId.HasValue)
        {
            query = query.Where(x => x.SupplierId == filter.SupplierId.Value);
        }

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderByDescending(x => x.UpdatedDate ?? x.CreatedDate)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new ProductListDto
            {
                Id = x.Id,
                SKU = x.SKU,
                Barcode = x.Barcode,
                Name = x.Name,
                CategoryName = x.Category.Name,
                BrandName = x.Brand.Name,
                SupplierName = x.Supplier.CompanyName,
                SalePrice = x.SalePrice,
                PurchasePrice = x.PurchasePrice,
                VatRate = x.VatRate,
                CriticalStockLevel = x.CriticalStockLevel,
                IsActive = x.IsActive,
                CreatedDate = x.CreatedDate,
                UpdatedDate = x.UpdatedDate
            })
            .ToListAsync();

        return new PagedResult<ProductListDto>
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
        var product = await _context.Products
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(x => x.Id == id);

        if (product is null)
        {
            return OperationResult.Failure("Urun geri alinamadi.", "Geri alinacak urun kaydi bulunamadi.");
        }

        if (!product.IsDeleted)
        {
            return OperationResult.Failure("Urun geri alinamadi.", "Bu urun zaten aktif durumda.");
        }

        if (await ProductSkuExistsAsync(product.SKU, id))
        {
            return OperationResult.Failure("Urun geri alinamadi.", "Bu SKU baska bir urunde kullanildigi icin urun geri alinamaz.");
        }

        if (!string.IsNullOrWhiteSpace(product.Barcode) && await ProductBarcodeExistsAsync(product.Barcode, id))
        {
            return OperationResult.Failure("Urun geri alinamadi.", "Bu barkod baska bir urunde kullanildigi icin urun geri alinamaz.");
        }

        if (!await _context.Categories.AnyAsync(x => x.Id == product.CategoryId))
        {
            return OperationResult.Failure("Urun geri alinamadi.", "Urunun bagli oldugu kategori mevcut olmadigi icin geri alinamaz.");
        }

        if (!await _context.Brands.AnyAsync(x => x.Id == product.BrandId))
        {
            return OperationResult.Failure("Urun geri alinamadi.", "Urunun bagli oldugu marka mevcut olmadigi icin geri alinamaz.");
        }

        if (!await _context.Suppliers.AnyAsync(x => x.Id == product.SupplierId))
        {
            return OperationResult.Failure("Urun geri alinamadi.", "Urunun bagli oldugu tedarikci mevcut olmadigi icin geri alinamaz.");
        }

        product.IsDeleted = false;
        product.IsActive = true;
        product.UpdatedDate = DateTime.UtcNow;

        await _context.SaveChangesAsync();
        await _auditService.WriteAsync(new AuditWriteDto
        {
            EntityName = AuditEntities.Product,
            EntityId = product.Id,
            Action = AuditActions.Restore,
            OldValues = BuildProductSnapshot(product, isDeletedOverride: true, isActiveOverride: false),
            NewValues = BuildProductSnapshot(product),
            AdditionalData = BuildProductMetadata(product)
        });
        await _cacheInvalidationService.InvalidateProductsAsync();
        await _cacheInvalidationService.InvalidateInventoryAsync();
        await _cacheInvalidationService.InvalidateDashboardAsync();
        await _cacheInvalidationService.InvalidateReportsAsync();
        await _cacheInvalidationService.InvalidateForecastsAsync();

        return OperationResult.Success("Urun basariyla geri alindi.");
    }

    private async Task<List<string>> ValidateLookupReferencesAsync(int categoryId, int brandId, int supplierId)
    {
        var categoryExists = await _context.Categories.AnyAsync(x => x.Id == categoryId);
        var brandExists = await _context.Brands.AnyAsync(x => x.Id == brandId);
        var supplierExists = await _context.Suppliers.AnyAsync(x => x.Id == supplierId);

        var errors = new List<string>();
        if (!categoryExists)
        {
            errors.Add("Secilen kategori kaydi bulunamadi.");
        }

        if (!brandExists)
        {
            errors.Add("Secilen marka kaydi bulunamadi.");
        }

        if (!supplierExists)
        {
            errors.Add("Secilen tedarikci kaydi bulunamadi.");
        }

        return errors;
    }

    private Task<bool> ProductSkuExistsAsync(string sku, int? excludedId = null)
    {
        return _context.Products
            .IgnoreQueryFilters()
            .AnyAsync(x => (!excludedId.HasValue || x.Id != excludedId.Value) && x.SKU == sku);
    }

    private Task<bool> ProductBarcodeExistsAsync(string barcode, int? excludedId = null)
    {
        return _context.Products
            .IgnoreQueryFilters()
            .AnyAsync(x => x.Barcode != null && (!excludedId.HasValue || x.Id != excludedId.Value) && x.Barcode == barcode);
    }

    private async Task<string> GenerateSkuAsync(int categoryId)
    {
        var categoryName = await _context.Categories
            .AsNoTracking()
            .Where(x => x.Id == categoryId)
            .Select(x => x.Name)
            .FirstOrDefaultAsync();

        var prefix = NormalizeSkuPrefixAscii(categoryName ?? string.Empty);
        var lastSequence = await _context.Products
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(x => x.SKU.Length >= 7)
            .Select(x => x.SKU)
            .ToListAsync();

        var nextSequence = lastSequence
            .Select(ParseSkuSequence)
            .Where(x => x.HasValue)
            .Select(x => x!.Value)
            .DefaultIfEmpty(0)
            .Max() + 1;

        while (true)
        {
            var candidate = $"{prefix}-{nextSequence:D6}";
            if (!await ProductSkuExistsAsync(candidate))
            {
                return candidate;
            }

            nextSequence++;
        }
    }

    private async Task<string> GenerateBarcodeAsync()
    {
        var existingBarcodes = await _context.Products
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(x => x.Barcode != null)
            .Select(x => x.Barcode!)
            .ToListAsync();

        var nextSequence = existingBarcodes
            .Select(ParseBarcodeSequence)
            .Where(x => x.HasValue)
            .Select(x => x!.Value)
            .DefaultIfEmpty(0L)
            .Max() + 1;

        while (true)
        {
            var candidate = $"869{nextSequence:D10}";
            if (!await ProductBarcodeExistsAsync(candidate))
            {
                return candidate;
            }

            nextSequence++;
        }
    }

    private static string NormalizeSkuPrefix(string categoryName)
    {
        if (string.IsNullOrWhiteSpace(categoryName))
        {
            return "PRD";
        }

        var normalized = categoryName
            .Trim()
            .ToUpperInvariant()
            .Replace("Ç", "C", StringComparison.Ordinal)
            .Replace("Ğ", "G", StringComparison.Ordinal)
            .Replace("İ", "I", StringComparison.Ordinal)
            .Replace("I", "I", StringComparison.Ordinal)
            .Replace("Ö", "O", StringComparison.Ordinal)
            .Replace("Ş", "S", StringComparison.Ordinal)
            .Replace("Ü", "U", StringComparison.Ordinal);

        var lettersOnly = new string(normalized.Where(char.IsLetter).ToArray());
        if (lettersOnly.Length < 3)
        {
            return "PRD";
        }

        return lettersOnly[..3];
    }

    private static int? ParseSkuSequence(string sku)
    {
        if (string.IsNullOrWhiteSpace(sku))
        {
            return null;
        }

        var parts = sku.Split('-', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length != 2 || parts[1].Length != 6)
        {
            return null;
        }

        return int.TryParse(parts[1], out var sequence) ? sequence : null;
    }

    private static string NormalizeSkuPrefixAscii(string categoryName)
    {
        if (string.IsNullOrWhiteSpace(categoryName))
        {
            return "PRD";
        }

        var normalized = categoryName
            .Trim()
            .Replace('ı', 'i')
            .Replace('İ', 'I')
            .ToUpperInvariant()
            .Normalize(NormalizationForm.FormD);

        var asciiLetters = new List<char>(normalized.Length);
        foreach (var character in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            asciiLetters.Add(character switch
            {
                'Ç' => 'C',
                'Ğ' => 'G',
                'Ö' => 'O',
                'Ş' => 'S',
                'Ü' => 'U',
                _ => character
            });
        }

        var lettersOnly = new string(asciiLetters.Where(char.IsLetter).ToArray());
        if (lettersOnly.Length < 3)
        {
            return "PRD";
        }

        return lettersOnly[..3];
    }

    private static long? ParseBarcodeSequence(string barcode)
    {
        if (string.IsNullOrWhiteSpace(barcode) || barcode.Length != 13 || !barcode.StartsWith("869", StringComparison.Ordinal))
        {
            return null;
        }

        var suffix = barcode[3..];
        return long.TryParse(suffix, out var sequence) ? sequence : null;
    }

    private static string NormalizeSkuPrefixSafe(string categoryName)
    {
        if (string.IsNullOrWhiteSpace(categoryName))
        {
            return "PRD";
        }

        var normalized = new string(categoryName
            .Trim()
            .ToUpperInvariant()
            .Select(character => character switch
            {
                'Ç' => 'C',
                'Ğ' => 'G',
                'İ' => 'I',
                'Ö' => 'O',
                'Ş' => 'S',
                'Ü' => 'U',
                _ => character
            })
            .ToArray());

        var lettersOnly = new string(normalized.Where(char.IsLetter).ToArray());
        if (lettersOnly.Length < 3)
        {
            return "PRD";
        }

        return lettersOnly[..3];
    }

    private static object BuildProductSnapshot(Product product, bool? isDeletedOverride = null, bool? isActiveOverride = null)
    {
        return new
        {
            product.SKU,
            product.Barcode,
            product.Name,
            product.Description,
            product.CategoryId,
            product.BrandId,
            product.SupplierId,
            product.PurchasePrice,
            product.SalePrice,
            product.VatRate,
            product.CriticalStockLevel,
            IsActive = isActiveOverride ?? product.IsActive,
            IsDeleted = isDeletedOverride ?? product.IsDeleted,
            product.UpdatedDate
        };
    }

    private static object BuildProductMetadata(Product product)
    {
        return new
        {
            product.Name,
            product.SKU,
            product.Barcode,
            product.CategoryId,
            product.BrandId,
            product.SupplierId
        };
    }
}
