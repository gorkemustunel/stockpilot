using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.IO.Compression;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using StockPilot.Application.Audits.Dtos;
using StockPilot.Application.Audits.Services;
using StockPilot.Application.Imports.Dtos;
using StockPilot.Application.Imports.Enums;
using StockPilot.Application.Imports.Services;
using StockPilot.Application.Products.Dtos;
using StockPilot.Application.Products.Services;
using StockPilot.Application.StockMovements.Dtos;
using StockPilot.Application.StockMovements.Services;
using StockPilot.Application.Suppliers.Dtos;
using StockPilot.Application.Suppliers.Services;
using StockPilot.Application.Notifications.Dtos;
using StockPilot.Application.Notifications.Services;
using StockPilot.Domain.Entities;
using StockPilot.Infrastructure.Services.Notifications;
using StockPilot.Domain.Enums;
using StockPilot.Infrastructure.Persistence;
using StockPilot.Shared.Constants;

namespace StockPilot.Infrastructure.Services.Imports;

public class ExcelImportService : IExcelImportService
{
    private const string ProductSheetName = "Products";
    private const string SupplierSheetName = "Suppliers";
    private const string InitialStockSheetName = "InitialStocks";
    private const string InstructionsSheetName = "Instructions";
    private const int MaxRows = 10000;
    private const int PreviewRowsLimit = 100;
    private const int ExportRowsLimit = 100000;
    private const int MaxFileSizeBytes = 10 * 1024 * 1024;
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(30);
    private static readonly EmailAddressAttribute EmailValidator = new();
    private static readonly string[] AcceptedBooleanTrueValues = ["true", "1", "evet", "yes"];
    private static readonly string[] AcceptedBooleanFalseValues = ["false", "0", "hayir", "hayır", "no"];
    private static readonly string[] ProductHeaders =
    [
        "ProductName",
        "SKU",
        "Barcode",
        "CategoryName",
        "BrandName",
        "SupplierName",
        "PurchasePrice",
        "SalePrice",
        "VatRate",
        "CriticalStockLevel",
        "Description",
        "IsActive"
    ];
    private static readonly string[] InitialStockHeaders =
    [
        "SKU",
        "WarehouseCode",
        "Quantity",
        "MovementDate",
        "ReferenceNo",
        "Description",
        "Mode"
    ];
    private static readonly string[] SupplierHeaders =
    [
        "CompanyName",
        "ContactName",
        "Phone",
        "Email",
        "TaxNumber",
        "Address",
        "IsActive"
    ];

    private readonly AppDbContext _context;
    private readonly IProductService _productService;
    private readonly ISupplierService _supplierService;
    private readonly IStockMovementService _stockMovementService;
    private readonly INotificationService _notificationService;
    private readonly IMemoryCache _memoryCache;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IAuditService _auditService;

    public ExcelImportService(
        AppDbContext context,
        IProductService productService,
        ISupplierService supplierService,
        IStockMovementService stockMovementService,
        INotificationService notificationService,
        IMemoryCache memoryCache,
        IHttpContextAccessor httpContextAccessor,
        IAuditService auditService)
    {
        _context = context;
        _productService = productService;
        _supplierService = supplierService;
        _stockMovementService = stockMovementService;
        _notificationService = notificationService;
        _memoryCache = memoryCache;
        _httpContextAccessor = httpContextAccessor;
        _auditService = auditService;
    }

    public ExcelImportService(
        AppDbContext context,
        IProductService productService,
        ISupplierService supplierService,
        IStockMovementService stockMovementService,
        IMemoryCache memoryCache,
        IHttpContextAccessor httpContextAccessor,
        IAuditService auditService)
        : this(context, productService, supplierService, stockMovementService, NullNotificationService.Instance, memoryCache, httpContextAccessor, auditService)
    {
    }

    public Task<byte[]> GenerateProductTemplateAsync()
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add(ProductSheetName);
        WriteHeaders(sheet, ProductHeaders);
        WriteProductTemplateSample(sheet);
        StyleTemplateSheet(sheet);

        var instructions = workbook.Worksheets.Add(InstructionsSheetName);
        WriteInstructionHeaders(instructions, "Urun Excel Ice Aktarma");
        WriteInstructionRows(instructions,
        [
            ("ProductName", "Zorunlu", "Urun adi"),
            ("SKU", "Opsiyonel", "Bos birakilirsa sistem otomatik SKU olusturur."),
            ("Barcode", "Opsiyonel", "Bos birakilirsa sistem otomatik barkod olusturur."),
            ("CategoryName", "Zorunlu", "Aktif kategori adi ile birebir/case-insensitive eslesmelidir."),
            ("BrandName", "Zorunlu", "Aktif marka adi ile eslesmelidir."),
            ("SupplierName", "Zorunlu", "Aktif tedarikci firma adi ile eslesmelidir."),
            ("PurchasePrice", "Zorunlu", "0 veya daha buyuk decimal"),
            ("SalePrice", "Zorunlu", "0 veya daha buyuk decimal"),
            ("VatRate", "Zorunlu", "0 veya daha buyuk decimal"),
            ("CriticalStockLevel", "Zorunlu", "0 veya daha buyuk tam sayi"),
            ("Description", "Opsiyonel", "En fazla 500 karakter"),
            ("IsActive", "Opsiyonel", "TRUE/FALSE, 1/0, Evet/Hayir, Yes/No")
        ]);
        StyleInstructionSheet(instructions);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return Task.FromResult(stream.ToArray());
    }

    public Task<byte[]> GenerateSupplierTemplateAsync()
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add(SupplierSheetName);
        WriteHeaders(sheet, SupplierHeaders);
        WriteSupplierTemplateSample(sheet);
        StyleTemplateSheet(sheet);
        ApplyTextFormat(sheet, 1, 4, 5);

        var instructions = workbook.Worksheets.Add(InstructionsSheetName);
        WriteInstructionHeaders(instructions, "Tedarikci Excel Ice Aktarma");
        WriteInstructionRows(instructions,
        [
            ("CompanyName", "Zorunlu", "Firma adi zorunludur, case-insensitive duplicate kontrolu yapilir."),
            ("ContactName", "Opsiyonel", "En fazla 100 karakter."),
            ("Phone", "Opsiyonel", "En fazla 30 karakter."),
            ("Email", "Opsiyonel", "Gecerli e-posta formati beklenir, en fazla 150 karakter."),
            ("TaxNumber", "Opsiyonel", "Text olarak okunur, bastaki sifirlar korunur, en fazla 50 karakter."),
            ("Address", "Opsiyonel", "En fazla 500 karakter."),
            ("IsActive", "Opsiyonel", "TRUE/FALSE, 1/0, Evet/Hayir, Yes/No."),
            ("UpdateExisting", "Opsiyon", "Ayni firma adinda aktif kayit varsa gunceller. Silinmis kayitlari geri almaz."),
            ("SkipDuplicates", "Opsiyon", "UpdateExisting kapaliyken duplicate satirlari atlayabilir.")
        ]);
        StyleInstructionSheet(instructions);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return Task.FromResult(stream.ToArray());
    }

    public Task<byte[]> GenerateInitialStockTemplateAsync()
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add(InitialStockSheetName);
        WriteHeaders(sheet, InitialStockHeaders);
        WriteInitialStockTemplateSample(sheet);
        StyleTemplateSheet(sheet);

        var instructions = workbook.Worksheets.Add(InstructionsSheetName);
        WriteInstructionHeaders(instructions, "Baslangic Stok / Stok Girisi Ice Aktarma");
        WriteInstructionRows(instructions,
        [
            ("SKU", "Zorunlu", "Aktif urun SKU degeri"),
            ("WarehouseCode", "Zorunlu", "Aktif depo kodu"),
            ("Quantity", "Zorunlu", "In icin 0'dan buyuk, Adjustment icin 0 veya daha buyuk tam sayi"),
            ("MovementDate", "Opsiyonel", "Bos ise UTC now kullanilir"),
            ("ReferenceNo", "Opsiyonel", "Bos ise sistem benzersiz referans uretir"),
            ("Description", "Opsiyonel", "Bos ise Excel stok ice aktarma"),
            ("Mode", "Opsiyonel", "In veya Adjustment. Varsayilan In")
        ]);
        StyleInstructionSheet(instructions);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return Task.FromResult(stream.ToArray());
    }

    public async Task<byte[]> ExportProductsForImportAsync(CancellationToken cancellationToken = default)
    {
        var products = await _context.Products
            .AsNoTracking()
            .OrderBy(x => x.Name)
            .Select(x => new
            {
                ProductName = x.Name,
                x.SKU,
                x.Barcode,
                CategoryName = x.Category.Name,
                BrandName = x.Brand.Name,
                SupplierName = x.Supplier.CompanyName,
                x.PurchasePrice,
                x.SalePrice,
                x.VatRate,
                x.CriticalStockLevel,
                x.Description,
                x.IsActive
            })
            .Take(ExportRowsLimit)
            .ToListAsync(cancellationToken);

        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add(ProductSheetName);
        WriteHeaders(sheet, ProductHeaders);

        for (var index = 0; index < products.Count; index++)
        {
            var row = index + 2;
            var product = products[index];
            sheet.Cell(row, 1).Value = product.ProductName;
            sheet.Cell(row, 2).Value = product.SKU;
            sheet.Cell(row, 3).Value = product.Barcode ?? string.Empty;
            sheet.Cell(row, 4).Value = product.CategoryName;
            sheet.Cell(row, 5).Value = product.BrandName;
            sheet.Cell(row, 6).Value = product.SupplierName;
            sheet.Cell(row, 7).Value = product.PurchasePrice;
            sheet.Cell(row, 8).Value = product.SalePrice;
            sheet.Cell(row, 9).Value = product.VatRate;
            sheet.Cell(row, 10).Value = product.CriticalStockLevel;
            sheet.Cell(row, 11).Value = product.Description ?? string.Empty;
            sheet.Cell(row, 12).Value = product.IsActive ? "TRUE" : "FALSE";
        }

        StyleTemplateSheet(sheet);
        ApplyTextFormat(sheet, 2, 3);
        ApplyDecimalFormat(sheet, 7, 8, 9);

        var instructions = workbook.Worksheets.Add(InstructionsSheetName);
        WriteInstructionHeaders(instructions, "Urunleri Import Formatinda Disa Aktar");
        WriteInstructionRows(instructions,
        [
            ("Round-trip", "Bilgi", "Bu dosya duzenlenip urun import ekranina tekrar yuklenebilir."),
            ("SKU / Barcode", "Bilgi", "Text formatinda disa aktarilir; bilimsel gosterime donusmez."),
            ("UpdateExisting", "Bilgi", "Tekrar yuklerken UpdateExisting secenegi ile guvenli guncelleme yapabilirsiniz.")
        ]);
        StyleInstructionSheet(instructions);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    public async Task<byte[]> ExportCurrentStocksForImportAsync(CancellationToken cancellationToken = default)
    {
        var stocks = await _context.Stocks
            .AsNoTracking()
            .Where(x => !x.Product.IsDeleted && !x.Warehouse.IsDeleted)
            .OrderBy(x => x.Warehouse.Code)
            .ThenBy(x => x.Product.SKU)
            .Select(x => new
            {
                x.Product.SKU,
                WarehouseCode = x.Warehouse.Code,
                x.Quantity
            })
            .Take(ExportRowsLimit)
            .ToListAsync(cancellationToken);

        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add(InitialStockSheetName);
        WriteHeaders(sheet, InitialStockHeaders);

        for (var index = 0; index < stocks.Count; index++)
        {
            var row = index + 2;
            var stock = stocks[index];
            sheet.Cell(row, 1).Value = stock.SKU;
            sheet.Cell(row, 2).Value = stock.WarehouseCode;
            sheet.Cell(row, 3).Value = stock.Quantity;
            sheet.Cell(row, 4).Value = string.Empty;
            sheet.Cell(row, 5).Value = string.Empty;
            sheet.Cell(row, 6).Value = "Mevcut stok export kaydi";
            sheet.Cell(row, 7).Value = "Adjustment";
        }

        StyleTemplateSheet(sheet);
        ApplyTextFormat(sheet, 1, 2, 5, 7);

        var instructions = workbook.Worksheets.Add(InstructionsSheetName);
        WriteInstructionHeaders(instructions, "Mevcut Stoklari Import Formatinda Disa Aktar");
        WriteInstructionRows(instructions,
        [
            ("Mode", "Bilgi", "Tum satirlar Adjustment olarak disa aktarilir; stok ustune ekleme yapmaz."),
            ("MovementDate", "Bilgi", "Bos birakilabilir. Tekrar importta UTC now kullanilir."),
            ("ReferenceNo", "Bilgi", "Bos birakilabilir; teknik duplicate guard import sirasinda uretilir.")
        ]);
        StyleInstructionSheet(instructions);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    public async Task<ImportPreviewDto> PreviewProductImportAsync(
        Stream fileStream,
        string fileName,
        ExcelImportOptionsDto options,
        CancellationToken cancellationToken = default)
    {
        var file = await ReadAndValidateFileAsync(fileStream, fileName, ProductSheetName, cancellationToken);
        var sheet = file.Workbook.Worksheet(ProductSheetName);
        var headerMap = BuildHeaderMap(sheet, ProductHeaderAliases());

        var categories = await _context.Categories
            .AsNoTracking()
            .Where(x => x.IsActive)
            .Select(x => new LookupRow(x.Id, x.Name))
            .ToListAsync(cancellationToken);
        var brands = await _context.Brands
            .AsNoTracking()
            .Where(x => x.IsActive)
            .Select(x => new LookupRow(x.Id, x.Name))
            .ToListAsync(cancellationToken);
        var suppliers = await _context.Suppliers
            .AsNoTracking()
            .Where(x => x.IsActive)
            .Select(x => new LookupRow(x.Id, x.CompanyName))
            .ToListAsync(cancellationToken);

        var categoryMap = categories.ToDictionary(x => NormalizeLookup(x.Name), x => x, StringComparer.Ordinal);
        var brandMap = brands.ToDictionary(x => NormalizeLookup(x.Name), x => x, StringComparer.Ordinal);
        var supplierMap = suppliers.ToDictionary(x => NormalizeLookup(x.Name), x => x, StringComparer.Ordinal);

        var products = await _context.Products
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Select(x => new ExistingProductRow
            {
                Id = x.Id,
                SKU = x.SKU,
                Barcode = x.Barcode,
                Name = x.Name
            })
            .ToListAsync(cancellationToken);

        var skuMap = products
            .Where(x => !string.IsNullOrWhiteSpace(x.SKU))
            .ToDictionary(x => x.SKU.Trim(), x => x, StringComparer.OrdinalIgnoreCase);
        var barcodeMap = products
            .Where(x => !string.IsNullOrWhiteSpace(x.Barcode))
            .ToDictionary(x => x.Barcode!.Trim(), x => x, StringComparer.OrdinalIgnoreCase);

        var rowStates = new List<ProductImportPreviewRowState>();
        var rowResults = new List<ImportRowResultDto>();
        var errors = new List<ImportErrorDto>();
        var seenSkus = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var seenBarcodes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (var row in EnumerateDataRows(sheet))
        {
            cancellationToken.ThrowIfCancellationRequested();

            var state = new ProductImportPreviewRowState { RowNumber = row.RowNumber() };
            var messages = new List<string>();
            var rowErrors = new List<ImportErrorDto>();
            var identifier = string.Empty;

            RejectFormulaCells(row, headerMap, rowErrors);

            var productName = ReadCellString(row, headerMap, "ProductName");
            var sku = ReadCellString(row, headerMap, "SKU");
            var barcode = ReadCellString(row, headerMap, "Barcode");
            var categoryName = ReadCellString(row, headerMap, "CategoryName");
            var brandName = ReadCellString(row, headerMap, "BrandName");
            var supplierName = ReadCellString(row, headerMap, "SupplierName");
            var description = ReadCellString(row, headerMap, "Description");
            identifier = !string.IsNullOrWhiteSpace(sku)
                ? sku
                : !string.IsNullOrWhiteSpace(barcode)
                    ? barcode
                    : productName;

            if (string.IsNullOrWhiteSpace(productName))
            {
                rowErrors.Add(CreateError(row.RowNumber(), "ProductName", "REQUIRED", "Urun adi zorunludur."));
            }
            else if (productName.Length > 100)
            {
                rowErrors.Add(CreateError(row.RowNumber(), "ProductName", "MAX_LENGTH", "Urun adi en fazla 100 karakter olabilir."));
            }

            if (!string.IsNullOrWhiteSpace(sku))
            {
                sku = sku.Trim();
                if (sku.Length > 50)
                {
                    rowErrors.Add(CreateError(row.RowNumber(), "SKU", "MAX_LENGTH", "SKU en fazla 50 karakter olabilir."));
                }
                else if (!seenSkus.TryAdd(sku, row.RowNumber()))
                {
                    rowErrors.Add(CreateError(row.RowNumber(), "SKU", "DUPLICATE_IN_FILE", $"Ayni SKU bu dosyada {seenSkus[sku]}. satirda da kullaniliyor."));
                }
            }

            if (!string.IsNullOrWhiteSpace(barcode))
            {
                barcode = barcode.Trim();
                if (barcode.Length > 50)
                {
                    rowErrors.Add(CreateError(row.RowNumber(), "Barcode", "MAX_LENGTH", "Barkod en fazla 50 karakter olabilir."));
                }
                else if (!seenBarcodes.TryAdd(barcode, row.RowNumber()))
                {
                    rowErrors.Add(CreateError(row.RowNumber(), "Barcode", "DUPLICATE_IN_FILE", $"Ayni barkod bu dosyada {seenBarcodes[barcode]}. satirda da kullaniliyor."));
                }
            }

            state.CategoryId = ResolveLookupId(categoryName, categoryMap, row.RowNumber(), "CategoryName", "Kategori kaydi bulunamadi.", rowErrors);
            state.BrandId = ResolveLookupId(brandName, brandMap, row.RowNumber(), "BrandName", "Marka kaydi bulunamadi.", rowErrors);
            state.SupplierId = ResolveLookupId(supplierName, supplierMap, row.RowNumber(), "SupplierName", "Tedarikci kaydi bulunamadi.", rowErrors);

            state.PurchasePrice = ParseDecimal(row, headerMap, "PurchasePrice", rowErrors, row.RowNumber(), minValue: 0m);
            state.SalePrice = ParseDecimal(row, headerMap, "SalePrice", rowErrors, row.RowNumber(), minValue: 0m);
            state.VatRate = ParseDecimal(row, headerMap, "VatRate", rowErrors, row.RowNumber(), minValue: 0m);
            state.CriticalStockLevel = ParseInteger(row, headerMap, "CriticalStockLevel", rowErrors, row.RowNumber(), minValue: 0);
            state.IsActive = ParseBoolean(row, headerMap, "IsActive", rowErrors, row.RowNumber()) ?? true;

            state.Name = productName?.Trim() ?? string.Empty;
            state.SKU = sku;
            state.Barcode = barcode;
            state.Description = description;

            var skuMatch = !string.IsNullOrWhiteSpace(sku) && skuMap.TryGetValue(sku, out var skuProduct) ? skuProduct : null;
            var barcodeMatch = !string.IsNullOrWhiteSpace(barcode) && barcodeMap.TryGetValue(barcode, out var barcodeProduct) ? barcodeProduct : null;
            if (skuMatch is not null && barcodeMatch is not null && skuMatch.Id != barcodeMatch.Id)
            {
                rowErrors.Add(CreateError(row.RowNumber(), "SKU/Barcode", "CONFLICT", "SKU ve barkod farkli urun kayitlariyla eslesiyor."));
            }

            var matchedProduct = skuMatch ?? barcodeMatch;
            state.ExistingProductId = matchedProduct?.Id;
            state.IsUpdate = matchedProduct is not null;

            if (matchedProduct is not null && !options.UpdateExisting)
            {
                if (options.SkipDuplicates)
                {
                    state.RowStatus = ImportRowStatus.Skipped;
                    messages.Add("Mevcut urun kaydi bulundu, satir atlanacak.");
                }
                else
                {
                    rowErrors.Add(CreateError(row.RowNumber(), "SKU/Barcode", "DUPLICATE_DB", "Urun veritabani kaydiyla cakistigi icin ice aktarma durduruldu."));
                }
            }

            if (rowErrors.Count == 0 && matchedProduct is not null && options.UpdateExisting)
            {
                messages.Add("Mevcut urun kaydi guncellenecek.");
            }

            if (rowErrors.Count == 0 && matchedProduct is null)
            {
                messages.Add("Yeni urun kaydi olusturulacak.");
            }

            state.Messages = messages;
            state.ErrorCount = rowErrors.Count;
            if (rowErrors.Count > 0)
            {
                state.RowStatus = ImportRowStatus.Error;
            }
            else if (state.RowStatus != ImportRowStatus.Skipped)
            {
                state.RowStatus = ImportRowStatus.Valid;
            }

            ApplyErrorMetadata(rowErrors, identifier, state.RowStatus == ImportRowStatus.Skipped ? ImportRowStatus.Skipped : ImportRowStatus.Error);
            errors.AddRange(rowErrors);
            rowStates.Add(state);
            rowResults.Add(new ImportRowResultDto
            {
                RowNumber = state.RowNumber,
                Identifier = identifier ?? string.Empty,
                Status = state.RowStatus,
                Messages = rowErrors.Count > 0
                    ? rowErrors.Select(x => x.Message).Concat(messages).ToList()
                    : messages
            });
        }

        var importToken = Guid.NewGuid().ToString("N");
        var preview = BuildPreviewDto(ImportType.Products, fileName, rowResults, errors, importToken);
        StoreCacheItem(importToken, new ImportCacheItem
        {
            ImportType = ImportType.Products,
            OwnerUserId = GetCurrentUserId(),
            CreatedUtc = DateTime.UtcNow,
            ProductRows = rowStates,
            PreviewErrors = errors,
            FileName = SanitizeFileName(fileName),
            Executed = false
        });

        file.Workbook.Dispose();
        return preview;
    }

    public async Task<ImportPreviewDto> PreviewSupplierImportAsync(
        Stream fileStream,
        string fileName,
        ExcelImportOptionsDto options,
        CancellationToken cancellationToken = default)
    {
        var file = await ReadAndValidateFileAsync(fileStream, fileName, SupplierSheetName, cancellationToken);
        var sheet = file.Workbook.Worksheet(SupplierSheetName);
        var headerMap = BuildHeaderMap(sheet, SupplierHeaderAliases());

        var suppliers = await _context.Suppliers
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Select(x => new ExistingSupplierRow
            {
                Id = x.Id,
                CompanyName = x.CompanyName,
                IsDeleted = x.IsDeleted
            })
            .ToListAsync(cancellationToken);

        var supplierMap = suppliers.ToDictionary(x => NormalizeLookup(x.CompanyName), x => x, StringComparer.Ordinal);
        var rowStates = new List<SupplierImportPreviewRowState>();
        var rowResults = new List<ImportRowResultDto>();
        var errors = new List<ImportErrorDto>();
        var seenCompanyNames = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (var row in EnumerateDataRows(sheet))
        {
            cancellationToken.ThrowIfCancellationRequested();

            var rowErrors = new List<ImportErrorDto>();
            var rowMessages = new List<string>();
            var state = new SupplierImportPreviewRowState { RowNumber = row.RowNumber() };

            RejectFormulaCells(row, headerMap, rowErrors);

            var companyName = ReadCellString(row, headerMap, "CompanyName");
            var contactName = ReadCellString(row, headerMap, "ContactName");
            var phone = ReadCellString(row, headerMap, "Phone");
            var email = ReadCellString(row, headerMap, "Email");
            var taxNumber = ReadCellString(row, headerMap, "TaxNumber");
            var address = ReadCellString(row, headerMap, "Address");

            state.CompanyName = companyName?.Trim() ?? string.Empty;
            state.ContactName = contactName?.Trim();
            state.Phone = phone?.Trim();
            state.Email = email?.Trim();
            state.TaxNumber = taxNumber?.Trim();
            state.Address = address?.Trim();
            state.IsActive = ParseBoolean(row, headerMap, "IsActive", rowErrors, row.RowNumber()) ?? true;

            if (string.IsNullOrWhiteSpace(state.CompanyName))
            {
                rowErrors.Add(CreateError(row.RowNumber(), "CompanyName", "REQUIRED", "Firma adi zorunludur."));
            }
            else
            {
                if (state.CompanyName.Length > 150)
                {
                    rowErrors.Add(CreateError(row.RowNumber(), "CompanyName", "MAX_LENGTH", "Firma adi en fazla 150 karakter olabilir.", state.CompanyName));
                }

                if (!seenCompanyNames.TryAdd(state.CompanyName, row.RowNumber()))
                {
                    rowErrors.Add(CreateError(row.RowNumber(), "CompanyName", "DUPLICATE_IN_FILE", $"Ayni firma adi bu dosyada {seenCompanyNames[state.CompanyName]}. satirda da kullaniliyor.", state.CompanyName));
                }
            }

            if (!string.IsNullOrWhiteSpace(state.ContactName) && state.ContactName.Length > 100)
            {
                rowErrors.Add(CreateError(row.RowNumber(), "ContactName", "MAX_LENGTH", "Yetkili kisi en fazla 100 karakter olabilir.", state.CompanyName));
            }

            if (!string.IsNullOrWhiteSpace(state.Phone) && state.Phone.Length > 30)
            {
                rowErrors.Add(CreateError(row.RowNumber(), "Phone", "MAX_LENGTH", "Telefon en fazla 30 karakter olabilir.", state.CompanyName));
            }

            if (!string.IsNullOrWhiteSpace(state.Email))
            {
                if (state.Email.Length > 150)
                {
                    rowErrors.Add(CreateError(row.RowNumber(), "Email", "MAX_LENGTH", "E-posta en fazla 150 karakter olabilir.", state.CompanyName));
                }
                else if (!EmailValidator.IsValid(state.Email))
                {
                    rowErrors.Add(CreateError(row.RowNumber(), "Email", "INVALID_EMAIL", "Gecerli bir e-posta adresi girin.", state.CompanyName));
                }
            }

            if (!string.IsNullOrWhiteSpace(state.TaxNumber) && state.TaxNumber.Length > 50)
            {
                rowErrors.Add(CreateError(row.RowNumber(), "TaxNumber", "MAX_LENGTH", "Vergi numarasi en fazla 50 karakter olabilir.", state.CompanyName));
            }

            if (!string.IsNullOrWhiteSpace(state.Address) && state.Address.Length > 500)
            {
                rowErrors.Add(CreateError(row.RowNumber(), "Address", "MAX_LENGTH", "Adres en fazla 500 karakter olabilir.", state.CompanyName));
            }

            if (!string.IsNullOrWhiteSpace(state.CompanyName) &&
                supplierMap.TryGetValue(NormalizeLookup(state.CompanyName), out var existingSupplier))
            {
                state.ExistingSupplierId = existingSupplier.Id;
                state.MatchesDeletedSupplier = existingSupplier.IsDeleted;
                state.IsUpdate = options.UpdateExisting && !existingSupplier.IsDeleted;

                if (existingSupplier.IsDeleted && options.UpdateExisting)
                {
                    rowErrors.Add(CreateError(row.RowNumber(), "CompanyName", "SOFT_DELETED_CONFLICT", "Bu isimde silinmis bir tedarikci mevcut. Once geri alma islemi yapin.", state.CompanyName));
                }
                else if (!options.UpdateExisting)
                {
                    if (options.SkipDuplicates)
                    {
                        state.RowStatus = ImportRowStatus.Skipped;
                        rowMessages.Add("Ayni firma adina sahip mevcut kayit bulundugu icin satir atlanacak.");
                    }
                    else
                    {
                        rowErrors.Add(CreateError(row.RowNumber(), "CompanyName", "DUPLICATE_DB", "Bu isimde bir tedarikci zaten mevcut.", state.CompanyName));
                    }
                }
                else if (!existingSupplier.IsDeleted)
                {
                    rowMessages.Add("Mevcut tedarikci kaydi guncellenecek.");
                }
            }
            else if (!string.IsNullOrWhiteSpace(state.CompanyName))
            {
                rowMessages.Add("Yeni tedarikci kaydi olusturulacak.");
            }

            state.Messages = rowMessages;
            state.ErrorCount = rowErrors.Count;
            if (rowErrors.Count > 0)
            {
                state.RowStatus = ImportRowStatus.Error;
            }
            else if (state.RowStatus != ImportRowStatus.Skipped)
            {
                state.RowStatus = ImportRowStatus.Valid;
            }

            ApplyErrorMetadata(rowErrors, state.CompanyName, state.RowStatus == ImportRowStatus.Skipped ? ImportRowStatus.Skipped : ImportRowStatus.Error);
            errors.AddRange(rowErrors);
            rowStates.Add(state);
            rowResults.Add(new ImportRowResultDto
            {
                RowNumber = state.RowNumber,
                Identifier = $"{state.CompanyName} | {state.ContactName ?? "-"} | {state.Phone ?? "-"} | {state.Email ?? "-"} | {state.TaxNumber ?? "-"}",
                Status = state.RowStatus,
                Messages = rowErrors.Count > 0
                    ? rowErrors.Select(x => x.Message).Concat(rowMessages).ToList()
                    : rowMessages
            });
        }

        var importToken = Guid.NewGuid().ToString("N");
        var preview = BuildPreviewDto(ImportType.Suppliers, fileName, rowResults, errors, importToken);
        StoreCacheItem(importToken, new ImportCacheItem
        {
            ImportType = ImportType.Suppliers,
            OwnerUserId = GetCurrentUserId(),
            CreatedUtc = DateTime.UtcNow,
            SupplierRows = rowStates,
            PreviewErrors = errors,
            FileName = SanitizeFileName(fileName),
            Executed = false
        });

        file.Workbook.Dispose();
        return preview;
    }

    public async Task<ImportPreviewDto> PreviewInitialStockImportAsync(
        Stream fileStream,
        string fileName,
        ExcelImportOptionsDto options,
        CancellationToken cancellationToken = default)
    {
        var file = await ReadAndValidateFileAsync(fileStream, fileName, InitialStockSheetName, cancellationToken);
        var sheet = file.Workbook.Worksheet(InitialStockSheetName);
        var headerMap = BuildHeaderMap(sheet, InitialStockHeaderAliases());

        var products = await _context.Products
            .AsNoTracking()
            .Where(x => x.IsActive)
            .Select(x => new LookupRow(x.Id, x.SKU))
            .ToListAsync(cancellationToken);
        var warehouses = await _context.Warehouses
            .AsNoTracking()
            .Where(x => x.IsActive)
            .Select(x => new LookupRow(x.Id, x.Code))
            .ToListAsync(cancellationToken);

        var productMap = products.ToDictionary(x => NormalizeLookup(x.Name), x => x, StringComparer.Ordinal);
        var warehouseMap = warehouses.ToDictionary(x => NormalizeLookup(x.Name), x => x, StringComparer.Ordinal);

        var rowStates = new List<InitialStockImportPreviewRowState>();
        var rowResults = new List<ImportRowResultDto>();
        var errors = new List<ImportErrorDto>();
        var importToken = Guid.NewGuid().ToString("N");

        foreach (var row in EnumerateDataRows(sheet))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var rowErrors = new List<ImportErrorDto>();
            var rowMessages = new List<string>();
            RejectFormulaCells(row, headerMap, rowErrors);

            var sku = ReadCellString(row, headerMap, "SKU");
            var warehouseCode = ReadCellString(row, headerMap, "WarehouseCode");
            var modeText = ReadCellString(row, headerMap, "Mode");
            var state = new InitialStockImportPreviewRowState
            {
                RowNumber = row.RowNumber(),
                SKU = sku?.Trim(),
                WarehouseCode = warehouseCode?.Trim()
            };

            if (string.IsNullOrWhiteSpace(state.SKU))
            {
                rowErrors.Add(CreateError(row.RowNumber(), "SKU", "REQUIRED", "SKU zorunludur."));
            }

            if (string.IsNullOrWhiteSpace(state.WarehouseCode))
            {
                rowErrors.Add(CreateError(row.RowNumber(), "WarehouseCode", "REQUIRED", "Depo kodu zorunludur."));
            }

            state.ProductId = ResolveLookupId(state.SKU, productMap, row.RowNumber(), "SKU", "SKU ile aktif urun bulunamadi.", rowErrors);
            state.WarehouseId = ResolveLookupId(state.WarehouseCode, warehouseMap, row.RowNumber(), "WarehouseCode", "Depo kodu ile aktif depo bulunamadi.", rowErrors);

            state.Mode = ParseStockMode(modeText, row.RowNumber(), rowErrors);
            state.Quantity = ParseInteger(row, headerMap, "Quantity", rowErrors, row.RowNumber(), minValue: 0);
            state.MovementDate = ParseDate(row, headerMap, "MovementDate", rowErrors, row.RowNumber()) ?? DateTime.UtcNow;
            state.ReferenceNo = ReadCellString(row, headerMap, "ReferenceNo")?.Trim() ?? string.Empty;
            state.Description = ReadCellString(row, headerMap, "Description")?.Trim() ?? string.Empty;

            if (state.Mode == StockImportMode.In && state.Quantity <= 0)
            {
                rowErrors.Add(CreateError(row.RowNumber(), "Quantity", "INVALID_QUANTITY", "In modu icin miktar 0'dan buyuk olmalidir."));
            }

            if (state.Mode == StockImportMode.Adjustment && state.Quantity < 0)
            {
                rowErrors.Add(CreateError(row.RowNumber(), "Quantity", "INVALID_QUANTITY", "Adjustment modu icin miktar 0 veya daha buyuk olmalidir."));
            }

            if (state.MovementDate > DateTime.UtcNow.AddDays(1))
            {
                rowMessages.Add("Hareket tarihi gelecekte gorunuyor, satir warning olarak isaretlendi.");
                state.RowStatus = ImportRowStatus.Warning;
            }

            state.ReferenceNo ??= $"IMP-STOCK-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{row.RowNumber()}";
            state.Description ??= "Excel stok ice aktarma";
            state.TechnicalReferenceNo = BuildTechnicalReference(importToken, row.RowNumber(), state.ReferenceNo);

            if (rowErrors.Count > 0)
            {
                state.RowStatus = ImportRowStatus.Error;
            }
            else if (state.RowStatus != ImportRowStatus.Warning)
            {
                state.RowStatus = ImportRowStatus.Valid;
            }

            ApplyErrorMetadata(rowErrors, $"{state.SKU} / {state.WarehouseCode}", state.RowStatus == ImportRowStatus.Warning ? ImportRowStatus.Warning : ImportRowStatus.Error);
            errors.AddRange(rowErrors);
            state.Messages = rowMessages;
            rowStates.Add(state);
            rowResults.Add(new ImportRowResultDto
            {
                RowNumber = state.RowNumber,
                Identifier = $"{state.SKU} / {state.WarehouseCode}",
                Status = state.RowStatus,
                Messages = rowErrors.Count > 0
                    ? rowErrors.Select(x => x.Message).Concat(rowMessages).ToList()
                    : rowMessages
            });
        }

        var preview = BuildPreviewDto(ImportType.InitialStocks, fileName, rowResults, errors, importToken);
        StoreCacheItem(importToken, new ImportCacheItem
        {
            ImportType = ImportType.InitialStocks,
            OwnerUserId = GetCurrentUserId(),
            CreatedUtc = DateTime.UtcNow,
            InitialStockRows = rowStates,
            PreviewErrors = errors,
            FileName = SanitizeFileName(fileName),
            Executed = false
        });

        file.Workbook.Dispose();
        return preview;
    }

    public async Task<ImportExecutionResultDto> ExecuteProductImportAsync(
        string importToken,
        ExcelImportOptionsDto options,
        CancellationToken cancellationToken = default)
    {
        var cacheItem = GetOwnedCacheItem(importToken, ImportType.Products);
        if (cacheItem.Executed && cacheItem.ExecutionResult is not null)
        {
            return cacheItem.ExecutionResult;
        }

        var rows = cacheItem.ProductRows ?? [];
        var executionErrors = new List<ImportErrorDto>();
        var importedRows = 0;
        var updatedRows = 0;
        var skippedRows = 0;
        var failedRows = 0;

        if (rows.Any(x => x.RowStatus == ImportRowStatus.Error))
        {
            var result = CreateExecutionResult(rows.Count, importedRows, updatedRows, skippedRows, rows.Count(x => x.RowStatus == ImportRowStatus.Error), cacheItem, executionErrors);
            cacheItem.Executed = true;
            cacheItem.ExecutionResult = result;
            StoreCacheItem(importToken, cacheItem);
            return result;
        }

        if (options.DryRun)
        {
            var dryRunResult = CreateExecutionResult(rows.Count, 0, 0, rows.Count, 0, cacheItem, executionErrors);
            cacheItem.Executed = true;
            cacheItem.ExecutionResult = dryRunResult;
            StoreCacheItem(importToken, cacheItem);
            return dryRunResult;
        }

        var ownsTransaction = options.StopOnFirstError && _context.Database.CurrentTransaction is null;
        using var transaction = ownsTransaction
            ? await _context.Database.BeginTransactionAsync(cancellationToken)
            : null;

        foreach (var row in rows.OrderBy(x => x.RowNumber))
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (row.RowStatus == ImportRowStatus.Skipped)
            {
                skippedRows++;
                continue;
            }

            var saveResult = await _productService.ImportAsync(new ImportProductCommandDto
            {
                ExistingProductId = row.ExistingProductId,
                SKU = row.SKU,
                Barcode = row.Barcode,
                Name = row.Name,
                Description = row.Description,
                CategoryId = row.CategoryId!.Value,
                BrandId = row.BrandId!.Value,
                SupplierId = row.SupplierId!.Value,
                PurchasePrice = row.PurchasePrice,
                SalePrice = row.SalePrice,
                VatRate = row.VatRate,
                CriticalStockLevel = row.CriticalStockLevel,
                IsActive = row.IsActive
            });

            if (!saveResult.Succeeded)
            {
                failedRows++;
                executionErrors.AddRange(saveResult.Errors.Select(x =>
                    CreateError(row.RowNumber, string.Empty, "EXECUTE_FAILED", x)));

                if (options.StopOnFirstError)
                {
                    if (transaction is not null)
                    {
                        await transaction.RollbackAsync(cancellationToken);
                    }

                    var failResult = CreateExecutionResult(rows.Count, 0, 0, 0, failedRows, cacheItem, executionErrors);
                    cacheItem.Executed = true;
                    cacheItem.ExecutionResult = failResult;
                    StoreCacheItem(importToken, cacheItem);
                    return failResult;
                }

                continue;
            }

            if (saveResult.IsUpdated)
            {
                updatedRows++;
            }
            else
            {
                importedRows++;
            }
        }

        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        var executionResult = CreateExecutionResult(rows.Count, importedRows, updatedRows, skippedRows, failedRows, cacheItem, executionErrors);
        cacheItem.Executed = true;
        cacheItem.ExecutionResult = executionResult;
        StoreCacheItem(importToken, cacheItem);
        await WriteImportAuditAsync(ImportType.Products, executionResult, new
        {
            FileName = cacheItem.FileName,
            TotalRows = rows.Count,
            ImportedRows = importedRows,
            UpdatedRows = updatedRows,
            SkippedRows = skippedRows,
            FailedRows = failedRows
        }, cancellationToken);
        await NotifyImportExecutionAsync(ImportType.Products, executionResult, cancellationToken);
        return executionResult;
    }

    public async Task<ImportExecutionResultDto> ExecuteSupplierImportAsync(
        string importToken,
        ExcelImportOptionsDto options,
        CancellationToken cancellationToken = default)
    {
        var cacheItem = GetOwnedCacheItem(importToken, ImportType.Suppliers);
        if (cacheItem.Executed && cacheItem.ExecutionResult is not null)
        {
            return cacheItem.ExecutionResult;
        }

        var rows = cacheItem.SupplierRows ?? [];
        var executionErrors = new List<ImportErrorDto>();
        var importedRows = 0;
        var updatedRows = 0;
        var skippedRows = 0;
        var failedRows = 0;

        if (rows.Any(x => x.RowStatus == ImportRowStatus.Error))
        {
            var previewFailResult = CreateExecutionResult(rows.Count, 0, 0, rows.Count(x => x.RowStatus == ImportRowStatus.Skipped), rows.Count(x => x.RowStatus == ImportRowStatus.Error), cacheItem, executionErrors);
            cacheItem.Executed = true;
            cacheItem.ExecutionResult = previewFailResult;
            StoreCacheItem(importToken, cacheItem);
            return previewFailResult;
        }

        if (options.DryRun)
        {
            var dryRunResult = CreateExecutionResult(rows.Count, 0, 0, rows.Count, 0, cacheItem, executionErrors);
            cacheItem.Executed = true;
            cacheItem.ExecutionResult = dryRunResult;
            StoreCacheItem(importToken, cacheItem);
            return dryRunResult;
        }

        var ownsTransaction = options.StopOnFirstError && _context.Database.CurrentTransaction is null;
        using var transaction = ownsTransaction
            ? await _context.Database.BeginTransactionAsync(cancellationToken)
            : null;

        foreach (var row in rows.OrderBy(x => x.RowNumber))
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (row.RowStatus == ImportRowStatus.Skipped)
            {
                skippedRows++;
                executionErrors.Add(CreateError(row.RowNumber, string.Empty, "SKIPPED", row.Messages.FirstOrDefault() ?? "Satir atlandi.", row.CompanyName, ImportRowStatus.Skipped));
                continue;
            }

            var saveResult = await _supplierService.SaveFromImportAsync(new ImportSupplierCommandDto
            {
                CompanyName = row.CompanyName,
                ContactName = row.ContactName,
                Phone = row.Phone,
                Email = row.Email,
                TaxNumber = row.TaxNumber,
                Address = row.Address,
                IsActive = row.IsActive,
                UpdateExisting = options.UpdateExisting,
                SkipDuplicates = options.SkipDuplicates
            }, cancellationToken);

            if (!saveResult.Succeeded)
            {
                failedRows++;
                executionErrors.AddRange(saveResult.Errors.Select(x =>
                    CreateError(row.RowNumber, string.Empty, "EXECUTE_FAILED", x, row.CompanyName, ImportRowStatus.Error)));

                if (options.StopOnFirstError)
                {
                    if (transaction is not null)
                    {
                        await transaction.RollbackAsync(cancellationToken);
                    }

                    var failResult = CreateExecutionResult(rows.Count, 0, 0, skippedRows, failedRows, cacheItem, executionErrors);
                    cacheItem.Executed = true;
                    cacheItem.ExecutionResult = failResult;
                    StoreCacheItem(importToken, cacheItem);
                    return failResult;
                }

                continue;
            }

            if (saveResult.IsSkipped)
            {
                skippedRows++;
                executionErrors.Add(CreateError(row.RowNumber, string.Empty, "SKIPPED", saveResult.Message, row.CompanyName, ImportRowStatus.Skipped));
                continue;
            }

            if (saveResult.IsUpdated)
            {
                updatedRows++;
            }
            else
            {
                importedRows++;
            }
        }

        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        var executionResult = CreateExecutionResult(rows.Count, importedRows, updatedRows, skippedRows, failedRows, cacheItem, executionErrors);
        cacheItem.Executed = true;
        cacheItem.ExecutionResult = executionResult;
        StoreCacheItem(importToken, cacheItem);
        await WriteImportAuditAsync(ImportType.Suppliers, executionResult, new
        {
            FileName = cacheItem.FileName,
            TotalRows = rows.Count,
            ImportedRows = importedRows,
            UpdatedRows = updatedRows,
            SkippedRows = skippedRows,
            FailedRows = failedRows
        }, cancellationToken);
        await NotifyImportExecutionAsync(ImportType.Suppliers, executionResult, cancellationToken);
        return executionResult;
    }

    public async Task<ImportExecutionResultDto> ExecuteInitialStockImportAsync(
        string importToken,
        ExcelImportOptionsDto options,
        CancellationToken cancellationToken = default)
    {
        var cacheItem = GetOwnedCacheItem(importToken, ImportType.InitialStocks);
        if (cacheItem.Executed && cacheItem.ExecutionResult is not null)
        {
            return cacheItem.ExecutionResult;
        }

        var rows = cacheItem.InitialStockRows ?? [];
        var executionErrors = new List<ImportErrorDto>();
        var importedRows = 0;
        var updatedRows = 0;
        var skippedRows = 0;
        var failedRows = 0;

        if (rows.Any(x => x.RowStatus == ImportRowStatus.Error))
        {
            var previewFailResult = CreateExecutionResult(rows.Count, 0, 0, 0, rows.Count(x => x.RowStatus == ImportRowStatus.Error), cacheItem, executionErrors);
            cacheItem.Executed = true;
            cacheItem.ExecutionResult = previewFailResult;
            StoreCacheItem(importToken, cacheItem);
            return previewFailResult;
        }

        if (options.DryRun)
        {
            var dryRunResult = CreateExecutionResult(rows.Count, 0, 0, rows.Count, 0, cacheItem, executionErrors);
            cacheItem.Executed = true;
            cacheItem.ExecutionResult = dryRunResult;
            StoreCacheItem(importToken, cacheItem);
            return dryRunResult;
        }

        var ownsTransaction = options.StopOnFirstError && _context.Database.CurrentTransaction is null;
        using var transaction = ownsTransaction
            ? await _context.Database.BeginTransactionAsync(cancellationToken)
            : null;

        foreach (var row in rows.OrderBy(x => x.RowNumber))
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (row.RowStatus == ImportRowStatus.Warning)
            {
                executionErrors.Add(CreateError(row.RowNumber, string.Empty, "WARNING", row.Messages.FirstOrDefault() ?? "Satir warning olarak isaretlendi.", $"{row.SKU} / {row.WarehouseCode}", ImportRowStatus.Warning));
            }

            var duplicateExists = await _context.StockMovements
                .AsNoTracking()
                .AnyAsync(x =>
                    x.ReferenceNo == row.TechnicalReferenceNo &&
                    x.ProductId == row.ProductId &&
                    x.WarehouseId == row.WarehouseId,
                    cancellationToken);

            if (duplicateExists)
            {
                skippedRows++;
                executionErrors.Add(CreateError(row.RowNumber, string.Empty, "SKIPPED", "Ayni import token ve satir icin hareket zaten olusturulmus.", $"{row.SKU} / {row.WarehouseCode}", ImportRowStatus.Skipped));
                continue;
            }

            var currentQuantity = await _context.Stocks
                .AsNoTracking()
                .Where(x => x.ProductId == row.ProductId && x.WarehouseId == row.WarehouseId)
                .Select(x => (decimal?)x.Quantity)
                .FirstOrDefaultAsync(cancellationToken) ?? 0m;

            if (row.Mode == StockImportMode.Adjustment && currentQuantity == row.Quantity)
            {
                skippedRows++;
                executionErrors.Add(CreateError(row.RowNumber, "Quantity", "SKIPPED", "Hedef stok mevcut stokla ayni oldugu icin satir atlandi.", $"{row.SKU} / {row.WarehouseCode}", ImportRowStatus.Skipped));
                continue;
            }

            var createDto = new CreateStockMovementDto
            {
                ProductId = row.ProductId!.Value,
                WarehouseId = row.WarehouseId!.Value,
                MovementType = row.Mode == StockImportMode.In ? StockMovementType.In : StockMovementType.Adjustment,
                Quantity = row.Mode == StockImportMode.In ? row.Quantity : 0,
                TargetQuantity = row.Mode == StockImportMode.Adjustment ? row.Quantity : null,
                MovementDate = row.MovementDate,
                ReferenceNo = row.TechnicalReferenceNo,
                Description = BuildStockImportDescription(row.Description, row.ReferenceNo)
            };

            var result = await _stockMovementService.CreateAsync(createDto);
            if (!result.Succeeded)
            {
                failedRows++;
                executionErrors.AddRange(result.Errors.Select(x =>
                    CreateError(row.RowNumber, string.Empty, "EXECUTE_FAILED", x)));

                if (options.StopOnFirstError)
                {
                    if (transaction is not null)
                    {
                        await transaction.RollbackAsync(cancellationToken);
                    }

                    var rollbackResult = CreateExecutionResult(rows.Count, 0, 0, 0, failedRows, cacheItem, executionErrors);
                    cacheItem.Executed = true;
                    cacheItem.ExecutionResult = rollbackResult;
                    StoreCacheItem(importToken, cacheItem);
                    return rollbackResult;
                }

                continue;
            }

            importedRows++;
        }

        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        var executionResult = CreateExecutionResult(rows.Count, importedRows, updatedRows, skippedRows, failedRows, cacheItem, executionErrors);
        cacheItem.Executed = true;
        cacheItem.ExecutionResult = executionResult;
        StoreCacheItem(importToken, cacheItem);
        await WriteImportAuditAsync(ImportType.InitialStocks, executionResult, new
        {
            FileName = cacheItem.FileName,
            TotalRows = rows.Count,
            ImportedRows = importedRows,
            UpdatedRows = updatedRows,
            SkippedRows = skippedRows,
            FailedRows = failedRows
        }, cancellationToken);
        await NotifyImportExecutionAsync(ImportType.InitialStocks, executionResult, cancellationToken);
        return executionResult;
    }

    public Task<ImportExecutionResultDto?> GetExecutionResultAsync(
        string importToken,
        ImportType importType,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var cacheItem = GetOwnedCacheItem(importToken, importType);
        return Task.FromResult(cacheItem.ExecutionResult);
    }

    private async Task<ValidatedImportFile> ReadAndValidateFileAsync(
        Stream fileStream,
        string fileName,
        string worksheetName,
        CancellationToken cancellationToken)
    {
        var sanitizedFileName = SanitizeFileName(fileName);
        ValidateExtension(sanitizedFileName);

        await using var buffer = new MemoryStream();
        await fileStream.CopyToAsync(buffer, cancellationToken);
        if (buffer.Length == 0)
        {
            throw new InvalidOperationException("Bos dosya ice aktarma icin kullanilamaz.");
        }

        if (buffer.Length > MaxFileSizeBytes)
        {
            throw new InvalidOperationException("Dosya boyutu 10 MB sinirini asiyor.");
        }

        var bytes = buffer.ToArray();
        ValidateZipPackage(bytes, worksheetName);

        try
        {
            var workbook = new XLWorkbook(new MemoryStream(bytes));
            if (!workbook.Worksheets.TryGetWorksheet(worksheetName, out var worksheet))
            {
                workbook.Dispose();
                throw new InvalidOperationException($"Beklenen worksheet bulunamadi: {worksheetName}");
            }

            var usedRows = worksheet.RowsUsed().Count();
            if (usedRows <= 1)
            {
                workbook.Dispose();
                throw new InvalidOperationException("Ice aktarilacak veri satiri bulunamadi.");
            }

            var dataRowCount = usedRows - 1;
            if (dataRowCount > MaxRows)
            {
                workbook.Dispose();
                throw new InvalidOperationException("Dosya 10.000 satir sinirini asiyor.");
            }

            return new ValidatedImportFile
            {
                FileName = sanitizedFileName,
                FileBytes = bytes,
                Workbook = workbook
            };
        }
        catch (InvalidOperationException)
        {
            throw;
        }
        catch
        {
            throw new InvalidOperationException("Gecersiz veya bozuk XLSX dosyasi.");
        }
    }

    private static void ValidateExtension(string fileName)
    {
        var extension = Path.GetExtension(fileName);
        if (!string.Equals(extension, ".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Yalnizca .xlsx uzantili dosyalar desteklenir.");
        }
    }

    private static void ValidateZipPackage(byte[] bytes, string worksheetName)
    {
        if (bytes.Length < 4 || bytes[0] != 0x50 || bytes[1] != 0x4B)
        {
            throw new InvalidOperationException("Dosya gecersiz XLSX/ZIP yapisina sahip.");
        }

        using var archive = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read, leaveOpen: false);
        if (archive.Entries.Count == 0)
        {
            throw new InvalidOperationException("XLSX dosyasi icinde worksheet bulunamadi.");
        }

        if (archive.Entries.Any(x =>
                x.FullName.Contains("vbaProject", StringComparison.OrdinalIgnoreCase) ||
                x.FullName.StartsWith("xl/externalLinks", StringComparison.OrdinalIgnoreCase) ||
                x.FullName.Equals("EncryptionInfo", StringComparison.OrdinalIgnoreCase) ||
                x.FullName.Equals("EncryptedPackage", StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException("Macro, external link veya sifre korumali dosyalar desteklenmiyor.");
        }

        var hasWorkbook = archive.Entries.Any(x => x.FullName.Equals("xl/workbook.xml", StringComparison.OrdinalIgnoreCase));
        if (!hasWorkbook)
        {
            throw new InvalidOperationException("Gecersiz XLSX workbook yapisi.");
        }
    }

    private static Dictionary<string, int> BuildHeaderMap(IXLWorksheet sheet, Dictionary<string, string[]> aliases)
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var headerRow = sheet.Row(1);
        foreach (var cell in headerRow.CellsUsed())
        {
            var header = cell.GetString().Trim();
            if (string.IsNullOrWhiteSpace(header))
            {
                continue;
            }

            foreach (var alias in aliases)
            {
                if (alias.Value.Any(x => string.Equals(x, header, StringComparison.OrdinalIgnoreCase)))
                {
                    map[alias.Key] = cell.Address.ColumnNumber;
                    break;
                }
            }
        }

        var missing = aliases.Keys.Where(x => !map.ContainsKey(x)).ToList();
        if (missing.Count > 0)
        {
            throw new InvalidOperationException($"Beklenen kolonlar eksik: {string.Join(", ", missing)}");
        }

        return map;
    }

    private static IEnumerable<IXLRow> EnumerateDataRows(IXLWorksheet sheet)
    {
        return sheet.RowsUsed().Where(x => x.RowNumber() > 1);
    }

    private static string? ReadCellString(IXLRow row, IReadOnlyDictionary<string, int> headerMap, string key)
    {
        if (!headerMap.TryGetValue(key, out var columnNumber))
        {
            return null;
        }

        var cell = row.Cell(columnNumber);
        return cell.IsEmpty() ? null : cell.GetString().Trim();
    }

    private static decimal ParseDecimal(
        IXLRow row,
        IReadOnlyDictionary<string, int> headerMap,
        string key,
        ICollection<ImportErrorDto> errors,
        int rowNumber,
        decimal minValue)
    {
        var raw = ReadCellString(row, headerMap, key);
        if (string.IsNullOrWhiteSpace(raw))
        {
            errors.Add(CreateError(rowNumber, key, "REQUIRED", $"{key} zorunludur."));
            return 0m;
        }

        raw = raw.Replace(" ", string.Empty, StringComparison.Ordinal)
            .Replace("TL", string.Empty, StringComparison.OrdinalIgnoreCase);

        if (!decimal.TryParse(raw, NumberStyles.Any, CultureInfo.GetCultureInfo("tr-TR"), out var value) &&
            !decimal.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out value))
        {
            errors.Add(CreateError(rowNumber, key, "INVALID_DECIMAL", $"{key} alaninda gecersiz sayisal deger var."));
            return 0m;
        }

        if (value < minValue)
        {
            errors.Add(CreateError(rowNumber, key, "MIN_VALUE", $"{key} alani {minValue} veya daha buyuk olmalidir."));
        }

        if (value > 9999999999999999.99m)
        {
            errors.Add(CreateError(rowNumber, key, "MAX_VALUE", $"{key} alani cok buyuk bir sayi iceriyor."));
        }

        return value;
    }

    private static int ParseInteger(
        IXLRow row,
        IReadOnlyDictionary<string, int> headerMap,
        string key,
        ICollection<ImportErrorDto> errors,
        int rowNumber,
        int minValue)
    {
        var raw = ReadCellString(row, headerMap, key);
        if (string.IsNullOrWhiteSpace(raw))
        {
            errors.Add(CreateError(rowNumber, key, "REQUIRED", $"{key} zorunludur."));
            return 0;
        }

        if (!int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
        {
            if (decimal.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out var decimalValue) &&
                decimalValue % 1 == 0 &&
                decimalValue <= int.MaxValue)
            {
                value = Convert.ToInt32(decimalValue);
            }
            else
            {
                errors.Add(CreateError(rowNumber, key, "INVALID_INTEGER", $"{key} alani tam sayi olmali."));
                return 0;
            }
        }

        if (value < minValue)
        {
            errors.Add(CreateError(rowNumber, key, "MIN_VALUE", $"{key} alani {minValue} veya daha buyuk olmalidir."));
        }

        return value;
    }

    private static bool? ParseBoolean(
        IXLRow row,
        IReadOnlyDictionary<string, int> headerMap,
        string key,
        ICollection<ImportErrorDto> errors,
        int rowNumber)
    {
        var raw = ReadCellString(row, headerMap, key);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var normalized = NormalizeLookup(raw);
        if (AcceptedBooleanTrueValues.Contains(normalized, StringComparer.Ordinal))
        {
            return true;
        }

        if (AcceptedBooleanFalseValues.Contains(normalized, StringComparer.Ordinal))
        {
            return false;
        }

        errors.Add(CreateError(rowNumber, key, "INVALID_BOOLEAN", "IsActive alani TRUE/FALSE, 1/0, Evet/Hayir veya Yes/No olmalidir."));
        return null;
    }

    private static DateTime? ParseDate(
        IXLRow row,
        IReadOnlyDictionary<string, int> headerMap,
        string key,
        ICollection<ImportErrorDto> errors,
        int rowNumber)
    {
        var raw = ReadCellString(row, headerMap, key);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        if (DateTime.TryParse(raw, CultureInfo.GetCultureInfo("tr-TR"), DateTimeStyles.AssumeLocal, out var trValue) ||
            DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out trValue))
        {
            return DateTime.SpecifyKind(trValue, DateTimeKind.Utc);
        }

        errors.Add(CreateError(rowNumber, key, "INVALID_DATE", $"{key} alaninda gecersiz tarih degeri var."));
        return null;
    }

    private static StockImportMode ParseStockMode(string? rawValue, int rowNumber, ICollection<ImportErrorDto> errors)
    {
        if (string.IsNullOrWhiteSpace(rawValue))
        {
            return StockImportMode.In;
        }

        if (string.Equals(rawValue.Trim(), "In", StringComparison.OrdinalIgnoreCase))
        {
            return StockImportMode.In;
        }

        if (string.Equals(rawValue.Trim(), "Adjustment", StringComparison.OrdinalIgnoreCase))
        {
            return StockImportMode.Adjustment;
        }

        errors.Add(CreateError(rowNumber, "Mode", "INVALID_MODE", "Mode alani yalnizca In veya Adjustment olabilir."));
        return StockImportMode.In;
    }

    private static int? ResolveLookupId(
        string? rawValue,
        IReadOnlyDictionary<string, LookupRow> lookupMap,
        int rowNumber,
        string columnName,
        string errorMessage,
        ICollection<ImportErrorDto> errors)
    {
        if (string.IsNullOrWhiteSpace(rawValue))
        {
            errors.Add(CreateError(rowNumber, columnName, "REQUIRED", $"{columnName} zorunludur."));
            return null;
        }

        if (!lookupMap.TryGetValue(NormalizeLookup(rawValue), out var row))
        {
            errors.Add(CreateError(rowNumber, columnName, "LOOKUP_NOT_FOUND", errorMessage));
            return null;
        }

        return row.Id;
    }

    private static void RejectFormulaCells(IXLRow row, IReadOnlyDictionary<string, int> headerMap, ICollection<ImportErrorDto> errors)
    {
        foreach (var pair in headerMap)
        {
            var cell = row.Cell(pair.Value);
            if (cell.HasFormula)
            {
                errors.Add(CreateError(row.RowNumber(), pair.Key, "FORMULA_NOT_ALLOWED", "Formula hucreleri desteklenmiyor, yalnizca sabit veri kullanin."));
            }
        }
    }

    private static string BuildTechnicalReference(string importToken, int rowNumber, string userReferenceNo)
    {
        var shortToken = importToken.Length > 8 ? importToken[..8] : importToken;
        return $"IMP-{shortToken}-{rowNumber:D5}-{userReferenceNo}";
    }

    private static string BuildStockImportDescription(string? userDescription, string visibleReferenceNo)
    {
        var description = string.IsNullOrWhiteSpace(userDescription)
            ? "Excel stok ice aktarma"
            : userDescription.Trim();
        return $"{description}{Environment.NewLine}[IMPORTREF:{visibleReferenceNo}]";
    }

    private static string NormalizeLookup(string value)
    {
        return value.Trim().ToLowerInvariant();
    }

    private static ImportPreviewDto BuildPreviewDto(
        ImportType importType,
        string fileName,
        IReadOnlyList<ImportRowResultDto> rowResults,
        IReadOnlyList<ImportErrorDto> errors,
        string importToken)
    {
        return new ImportPreviewDto
        {
            ImportType = importType,
            FileName = SanitizeFileName(fileName),
            TotalRows = rowResults.Count,
            ValidRows = rowResults.Count(x => x.Status == ImportRowStatus.Valid),
            WarningRows = rowResults.Count(x => x.Status == ImportRowStatus.Warning),
            ErrorRows = rowResults.Count(x => x.Status == ImportRowStatus.Error),
            Rows = rowResults.Take(PreviewRowsLimit).ToList(),
            Errors = errors,
            ImportToken = importToken
        };
    }

    private ImportExecutionResultDto CreateExecutionResult(
        int totalRows,
        int importedRows,
        int updatedRows,
        int skippedRows,
        int failedRows,
        ImportCacheItem cacheItem,
        IReadOnlyList<ImportErrorDto> executionErrors)
    {
        var reportRows = BuildReportRows(cacheItem, executionErrors);
        var needsErrorReport = reportRows.Count > 0;
        var result = new ImportExecutionResultDto
        {
            TotalRows = totalRows,
            ImportedRows = importedRows,
            UpdatedRows = updatedRows,
            SkippedRows = skippedRows,
            FailedRows = failedRows,
            Errors = executionErrors
        };

        if (!needsErrorReport)
        {
            return result;
        }

        var workbookBytes = BuildErrorWorkbook(reportRows);
        result.ErrorReportFileName = $"Import_Errors_{DateTime.UtcNow:yyyyMMdd_HHmm}.xlsx";
        result.ErrorReportBytes = workbookBytes;
        return result;
    }

    private static List<ImportErrorDto> BuildReportRows(ImportCacheItem cacheItem, IReadOnlyList<ImportErrorDto> executionErrors)
    {
        var reportRows = new List<ImportErrorDto>();
        if (cacheItem.PreviewErrors is not null)
        {
            reportRows.AddRange(cacheItem.PreviewErrors);
        }

        reportRows.AddRange(GetPreviewStatusRows(cacheItem));
        reportRows.AddRange(executionErrors);

        return reportRows
            .GroupBy(x => $"{x.RowNumber}|{x.Identifier}|{x.Status}|{x.ColumnName}|{x.ErrorCode}|{x.Message}", StringComparer.Ordinal)
            .Select(x => x.First())
            .OrderBy(x => x.RowNumber)
            .ThenBy(x => x.Status)
            .ToList();
    }

    private static IEnumerable<ImportErrorDto> GetPreviewStatusRows(ImportCacheItem cacheItem)
    {
        if (cacheItem.ProductRows is not null)
        {
            foreach (var row in cacheItem.ProductRows.Where(x => x.RowStatus is ImportRowStatus.Skipped or ImportRowStatus.Warning))
            {
                foreach (var message in row.Messages)
                {
                    yield return CreateError(
                        row.RowNumber,
                        string.Empty,
                        row.RowStatus == ImportRowStatus.Skipped ? "SKIPPED" : "WARNING",
                        message,
                        !string.IsNullOrWhiteSpace(row.SKU) ? row.SKU : !string.IsNullOrWhiteSpace(row.Barcode) ? row.Barcode : row.Name,
                        row.RowStatus);
                }
            }
        }

        if (cacheItem.SupplierRows is not null)
        {
            foreach (var row in cacheItem.SupplierRows.Where(x => x.RowStatus is ImportRowStatus.Skipped or ImportRowStatus.Warning))
            {
                foreach (var message in row.Messages)
                {
                    yield return CreateError(
                        row.RowNumber,
                        string.Empty,
                        row.RowStatus == ImportRowStatus.Skipped ? "SKIPPED" : "WARNING",
                        message,
                        row.CompanyName,
                        row.RowStatus);
                }
            }
        }

        if (cacheItem.InitialStockRows is not null)
        {
            foreach (var row in cacheItem.InitialStockRows.Where(x => x.RowStatus is ImportRowStatus.Skipped or ImportRowStatus.Warning))
            {
                foreach (var message in row.Messages)
                {
                    yield return CreateError(
                        row.RowNumber,
                        string.Empty,
                        row.RowStatus == ImportRowStatus.Skipped ? "SKIPPED" : "WARNING",
                        message,
                        $"{row.SKU} / {row.WarehouseCode}",
                        row.RowStatus);
                }
            }
        }
    }

    private static byte[] BuildErrorWorkbook(IReadOnlyList<ImportErrorDto> errors)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Errors");
        var headers = new[] { "RowNumber", "Identifier", "Status", "Column", "ErrorCode", "Message" };
        for (var i = 0; i < headers.Length; i++)
        {
            sheet.Cell(1, i + 1).Value = headers[i];
        }

        for (var rowIndex = 0; rowIndex < errors.Count; rowIndex++)
        {
            var row = rowIndex + 2;
            var error = errors[rowIndex];
            sheet.Cell(row, 1).Value = error.RowNumber;
            sheet.Cell(row, 2).Value = error.Identifier;
            sheet.Cell(row, 3).Value = error.Status.ToString();
            sheet.Cell(row, 4).Value = error.ColumnName;
            sheet.Cell(row, 5).Value = error.ErrorCode;
            sheet.Cell(row, 6).Value = error.Message;
        }

        sheet.Row(1).Style.Font.Bold = true;
        sheet.Row(1).Style.Fill.BackgroundColor = XLColor.FromHtml("#FEE2E2");
        sheet.SheetView.FreezeRows(1);
        sheet.RangeUsed()?.SetAutoFilter();
        sheet.Columns().AdjustToContents();

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private void StoreCacheItem(string token, ImportCacheItem cacheItem)
    {
        _memoryCache.Set(token, cacheItem, new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = CacheDuration
        });
    }

    private ImportCacheItem GetOwnedCacheItem(string token, ImportType expectedType)
    {
        if (!_memoryCache.TryGetValue<ImportCacheItem>(token, out var item) || item is null)
        {
            throw new InvalidOperationException("Import token bulunamadi veya suresi doldu.");
        }

        if (!string.Equals(item.OwnerUserId, GetCurrentUserId(), StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Bu import token baska bir kullaniciya ait.");
        }

        if (item.ImportType != expectedType)
        {
            throw new InvalidOperationException("Import token beklenen islem turu ile eslesmiyor.");
        }

        return item;
    }

    private string GetCurrentUserId()
    {
        return _httpContextAccessor.HttpContext?.User.FindFirst("http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier")?.Value
               ?? _httpContextAccessor.HttpContext?.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
               ?? throw new InvalidOperationException("Import islemi icin kullanici baglami bulunamadi.");
    }

    private async Task NotifyImportExecutionAsync(ImportType importType, ImportExecutionResultDto result, CancellationToken cancellationToken)
    {
        if (!int.TryParse(GetCurrentUserId(), out var userId))
        {
            return;
        }

        var typeLabel = importType switch
        {
            ImportType.Products => "Urun",
            ImportType.Suppliers => "Tedarikci",
            ImportType.InitialStocks => "Baslangic stok",
            _ => importType.ToString()
        };

        var notificationType = result.FailedRows > 0 ? NotificationType.ExcelImportFailed : NotificationType.ExcelImportCompleted;
        var title = result.FailedRows > 0
            ? $"{typeLabel} aktarimi hata verdi"
            : $"{typeLabel} aktarimi tamamlandi";
        var message = result.FailedRows > 0
            ? $"{typeLabel} aktariminda {result.FailedRows} satir hata verdi."
            : $"{typeLabel} aktariminda {result.ImportedRows + result.UpdatedRows} satir basariyla işlendi.";

        await _notificationService.CreateAsync(new CreateNotificationDto
        {
            Type = notificationType,
            Priority = result.FailedRows > 0 ? NotificationPriority.High : NotificationPriority.Normal,
            Channel = NotificationChannel.InApp,
            Title = title,
            Message = message,
            EntityType = importType.ToString(),
            EntityId = null,
            RecipientUserIds = [userId],
            CreatedByUserId = userId,
            CreatedBy = _httpContextAccessor.HttpContext?.User.Identity?.Name ?? "System",
            DeepLink = "/Import"
        }, cancellationToken);
    }

    private static string SanitizeFileName(string fileName)
    {
        return Path.GetFileName(fileName ?? string.Empty);
    }

    private static Dictionary<string, string[]> ProductHeaderAliases()
    {
        return new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["ProductName"] = ["ProductName", "UrunAdi", "Urun Adi"],
            ["SKU"] = ["SKU"],
            ["Barcode"] = ["Barcode", "Barkod"],
            ["CategoryName"] = ["CategoryName", "KategoriAdi", "Kategori Adi"],
            ["BrandName"] = ["BrandName", "MarkaAdi", "Marka Adi"],
            ["SupplierName"] = ["SupplierName", "TedarikciAdi", "Tedarikci Adi", "Tedarikci", "FirmaAdi", "Firma Adi"],
            ["PurchasePrice"] = ["PurchasePrice", "AlisFiyati", "Alis Fiyati"],
            ["SalePrice"] = ["SalePrice", "SatisFiyati", "Satis Fiyati"],
            ["VatRate"] = ["VatRate", "KdvOrani", "KDV Orani"],
            ["CriticalStockLevel"] = ["CriticalStockLevel", "KritikStokSeviyesi", "Kritik Stok Seviyesi"],
            ["Description"] = ["Description", "Aciklama"],
            ["IsActive"] = ["IsActive", "AktifMi", "Aktif Mi"]
        };
    }

    private static Dictionary<string, string[]> InitialStockHeaderAliases()
    {
        return new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["SKU"] = ["SKU"],
            ["WarehouseCode"] = ["WarehouseCode", "DepoKodu", "Depo Kodu"],
            ["Quantity"] = ["Quantity", "Miktar"],
            ["MovementDate"] = ["MovementDate", "HareketTarihi", "Hareket Tarihi"],
            ["ReferenceNo"] = ["ReferenceNo", "ReferansNo", "Referans No"],
            ["Description"] = ["Description", "Aciklama"],
            ["Mode"] = ["Mode", "Mod"]
        };
    }

    private static Dictionary<string, string[]> SupplierHeaderAliases()
    {
        return new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["CompanyName"] = ["CompanyName", "FirmaAdi", "Firma Adi"],
            ["ContactName"] = ["ContactName", "Yetkili", "YetkiliKisi", "Yetkili Kisi"],
            ["Phone"] = ["Phone", "Telefon"],
            ["Email"] = ["Email", "Eposta", "E-posta"],
            ["TaxNumber"] = ["TaxNumber", "VergiNo", "Vergi No"],
            ["Address"] = ["Address", "Adres"],
            ["IsActive"] = ["IsActive", "AktifMi", "Aktif Mi"]
        };
    }

    private static ImportErrorDto CreateError(
        int rowNumber,
        string columnName,
        string errorCode,
        string message,
        string? identifier = null,
        ImportRowStatus status = ImportRowStatus.Error)
    {
        return new ImportErrorDto
        {
            RowNumber = rowNumber,
            Identifier = identifier ?? string.Empty,
            Status = status,
            ColumnName = columnName,
            ErrorCode = errorCode,
            Message = message
        };
    }

    private static void ApplyErrorMetadata(ICollection<ImportErrorDto> errors, string? identifier, ImportRowStatus status)
    {
        foreach (var error in errors)
        {
            if (string.IsNullOrWhiteSpace(error.Identifier))
            {
                error.Identifier = identifier ?? string.Empty;
            }

            error.Status = status;
        }
    }

    private Task WriteImportAuditAsync(
        ImportType importType,
        ImportExecutionResultDto result,
        object metadata,
        CancellationToken cancellationToken)
    {
        var action = importType == ImportType.InitialStocks ? AuditActions.InitialImport : AuditActions.Import;
        var importName = importType switch
        {
            ImportType.Products => "Product Import",
            ImportType.Suppliers => "Supplier Import",
            ImportType.InitialStocks => "Stock Import",
            _ => importType.ToString()
        };

        return _auditService.WriteAsync(new AuditWriteDto
        {
            EntityName = AuditEntities.ExcelImport,
            Action = action,
            Success = result.FailedRows == 0,
            NewValues = new
            {
                result.TotalRows,
                result.ImportedRows,
                result.UpdatedRows,
                result.SkippedRows,
                result.FailedRows
            },
            AdditionalData = new
            {
                Name = importName,
                metadata
            }
        }, cancellationToken);
    }

    private static void WriteHeaders(IXLWorksheet sheet, IReadOnlyList<string> headers)
    {
        for (var i = 0; i < headers.Count; i++)
        {
            sheet.Cell(1, i + 1).Value = headers[i];
        }
    }

    private static void WriteProductTemplateSample(IXLWorksheet sheet)
    {
        sheet.Cell(2, 1).Value = "Ornek Lavabo Bataryasi";
        sheet.Cell(2, 2).Value = string.Empty;
        sheet.Cell(2, 3).Value = string.Empty;
        sheet.Cell(2, 4).Value = "Banyo";
        sheet.Cell(2, 5).Value = "Ornek Marka";
        sheet.Cell(2, 6).Value = "Ornek Tedarikci";
        sheet.Cell(2, 7).Value = 1250.50m;
        sheet.Cell(2, 8).Value = 1799.90m;
        sheet.Cell(2, 9).Value = 20m;
        sheet.Cell(2, 10).Value = 5;
        sheet.Cell(2, 11).Value = "Ornek aciklama";
        sheet.Cell(2, 12).Value = "TRUE";
    }

    private static void WriteSupplierTemplateSample(IXLWorksheet sheet)
    {
        sheet.Cell(2, 1).Value = "Ornek Tedarikci A.S.";
        sheet.Cell(2, 2).Value = "Ayse Kaya";
        sheet.Cell(2, 3).Value = "02120000000";
        sheet.Cell(2, 4).Value = "ornek@tedarikci.local";
        sheet.Cell(2, 5).Value = "0001234567";
        sheet.Cell(2, 6).Value = "Istanbul / Turkiye";
        sheet.Cell(2, 7).Value = "TRUE";
    }

    private static void WriteInitialStockTemplateSample(IXLWorksheet sheet)
    {
        sheet.Cell(2, 1).Value = "BAN-000001";
        sheet.Cell(2, 2).Value = "MAIN";
        sheet.Cell(2, 3).Value = 25;
        sheet.Cell(2, 4).Value = DateTime.UtcNow;
        sheet.Cell(2, 5).Value = "IMP-STOCK-EXAMPLE";
        sheet.Cell(2, 6).Value = "Excel stok ice aktarma";
        sheet.Cell(2, 7).Value = "In";
    }

    private static void StyleTemplateSheet(IXLWorksheet sheet)
    {
        sheet.Row(1).Style.Font.Bold = true;
        sheet.Row(1).Style.Fill.BackgroundColor = XLColor.FromHtml("#E2E8F0");
        sheet.SheetView.FreezeRows(1);
        sheet.RangeUsed()?.SetAutoFilter();
        sheet.Columns().AdjustToContents();
    }

    private static void ApplyTextFormat(IXLWorksheet sheet, params int[] columnNumbers)
    {
        foreach (var columnNumber in columnNumbers)
        {
            sheet.Column(columnNumber).Style.NumberFormat.Format = "@";
        }
    }

    private static void ApplyDecimalFormat(IXLWorksheet sheet, params int[] columnNumbers)
    {
        foreach (var columnNumber in columnNumbers)
        {
            sheet.Column(columnNumber).Style.NumberFormat.Format = "#,##0.00";
        }
    }

    private static void WriteInstructionHeaders(IXLWorksheet sheet, string title)
    {
        sheet.Cell(1, 1).Value = title;
        sheet.Cell(2, 1).Value = "Kolon";
        sheet.Cell(2, 2).Value = "Zorunluluk";
        sheet.Cell(2, 3).Value = "Aciklama";
    }

    private static void WriteInstructionRows(IXLWorksheet sheet, IReadOnlyList<(string Column, string Requirement, string Description)> rows)
    {
        for (var i = 0; i < rows.Count; i++)
        {
            var line = i + 3;
            sheet.Cell(line, 1).Value = rows[i].Column;
            sheet.Cell(line, 2).Value = rows[i].Requirement;
            sheet.Cell(line, 3).Value = rows[i].Description;
        }
    }

    private static void StyleInstructionSheet(IXLWorksheet sheet)
    {
        sheet.Cell(1, 1).Style.Font.Bold = true;
        sheet.Cell(1, 1).Style.Font.FontSize = 14;
        sheet.Range(2, 1, 2, 3).Style.Font.Bold = true;
        sheet.Range(2, 1, 2, 3).Style.Fill.BackgroundColor = XLColor.FromHtml("#DBEAFE");
        sheet.SheetView.FreezeRows(2);
        sheet.Columns().AdjustToContents();
    }

    private sealed class ValidatedImportFile
    {
        public string FileName { get; set; } = string.Empty;
        public byte[] FileBytes { get; set; } = [];
        public XLWorkbook Workbook { get; set; } = null!;
    }

    private sealed class ImportCacheItem
    {
        public ImportType ImportType { get; set; }
        public string OwnerUserId { get; set; } = string.Empty;
        public DateTime CreatedUtc { get; set; }
        public string FileName { get; set; } = string.Empty;
        public bool Executed { get; set; }
        public ImportExecutionResultDto? ExecutionResult { get; set; }
        public List<ImportErrorDto>? PreviewErrors { get; set; }
        public List<ProductImportPreviewRowState>? ProductRows { get; set; }
        public List<SupplierImportPreviewRowState>? SupplierRows { get; set; }
        public List<InitialStockImportPreviewRowState>? InitialStockRows { get; set; }
    }

    private sealed class ProductImportPreviewRowState
    {
        public int RowNumber { get; set; }
        public ImportRowStatus RowStatus { get; set; }
        public int? ExistingProductId { get; set; }
        public string? SKU { get; set; }
        public string? Barcode { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int? CategoryId { get; set; }
        public int? BrandId { get; set; }
        public int? SupplierId { get; set; }
        public decimal PurchasePrice { get; set; }
        public decimal SalePrice { get; set; }
        public decimal VatRate { get; set; }
        public int CriticalStockLevel { get; set; }
        public bool IsActive { get; set; }
        public bool IsUpdate { get; set; }
        public int ErrorCount { get; set; }
        public IReadOnlyList<string> Messages { get; set; } = [];
    }

    private sealed class SupplierImportPreviewRowState
    {
        public int RowNumber { get; set; }
        public ImportRowStatus RowStatus { get; set; }
        public int? ExistingSupplierId { get; set; }
        public string CompanyName { get; set; } = string.Empty;
        public string? ContactName { get; set; }
        public string? Phone { get; set; }
        public string? Email { get; set; }
        public string? TaxNumber { get; set; }
        public string? Address { get; set; }
        public bool IsActive { get; set; }
        public bool IsUpdate { get; set; }
        public bool MatchesDeletedSupplier { get; set; }
        public int ErrorCount { get; set; }
        public IReadOnlyList<string> Messages { get; set; } = [];
    }

    private sealed class InitialStockImportPreviewRowState
    {
        public int RowNumber { get; set; }
        public ImportRowStatus RowStatus { get; set; }
        public int? ProductId { get; set; }
        public int? WarehouseId { get; set; }
        public string? SKU { get; set; }
        public string? WarehouseCode { get; set; }
        public int Quantity { get; set; }
        public DateTime MovementDate { get; set; }
        public string ReferenceNo { get; set; } = string.Empty;
        public string TechnicalReferenceNo { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public StockImportMode Mode { get; set; }
        public IReadOnlyList<string> Messages { get; set; } = [];
    }

    private sealed class ExistingProductRow
    {
        public int Id { get; set; }
        public string SKU { get; set; } = string.Empty;
        public string? Barcode { get; set; }
        public string Name { get; set; } = string.Empty;
    }

    private sealed class ExistingSupplierRow
    {
        public int Id { get; set; }
        public string CompanyName { get; set; } = string.Empty;
        public bool IsDeleted { get; set; }
    }

    private sealed record LookupRow(int Id, string Name);

    private enum StockImportMode
    {
        In = 1,
        Adjustment = 2
    }
}
