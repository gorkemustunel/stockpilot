using System.Security.Claims;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using StockPilot.Application.Imports.Dtos;
using StockPilot.Application.Imports.Enums;
using StockPilot.Domain.Entities;
using StockPilot.Domain.Enums;
using StockPilot.Infrastructure.Persistence;
using StockPilot.Infrastructure.Services.Audits;
using StockPilot.Infrastructure.Services.Imports;
using StockPilot.Infrastructure.Services.Products;
using StockPilot.Infrastructure.Services.StockMovements;
using StockPilot.Infrastructure.Services.Suppliers;
using StockPilot.Infrastructure.Services.Workflows;
using Xunit;

namespace StockPilot.Tests.Imports;

public class ExcelImportServiceTests
{
    [Fact]
    public async Task GenerateProductTemplate_ShouldContainExpectedSheetsAndHeaders()
    {
        await using var harness = await ExcelImportTestHarness.CreateAsync();

        var bytes = await harness.CreateImportService().GenerateProductTemplateAsync();

        using var workbook = new XLWorkbook(new MemoryStream(bytes));
        Assert.Contains("Products", workbook.Worksheets.Select(x => x.Name));
        Assert.Contains("Instructions", workbook.Worksheets.Select(x => x.Name));

        var productSheet = workbook.Worksheet("Products");
        var headers = Enumerable.Range(1, 12)
            .Select(index => productSheet.Cell(1, index).GetString())
            .ToArray();

        var expectedHeaders = new[]
        {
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
        };

        Assert.Equal(expectedHeaders, headers);
    }

    [Fact]
    public async Task GenerateSupplierTemplate_ShouldContainExpectedSheetsAndHeaders()
    {
        await using var harness = await ExcelImportTestHarness.CreateAsync();

        var bytes = await harness.CreateImportService().GenerateSupplierTemplateAsync();

        using var workbook = new XLWorkbook(new MemoryStream(bytes));
        Assert.Contains("Suppliers", workbook.Worksheets.Select(x => x.Name));
        Assert.Contains("Instructions", workbook.Worksheets.Select(x => x.Name));

        var supplierSheet = workbook.Worksheet("Suppliers");
        var headers = Enumerable.Range(1, 7)
            .Select(index => supplierSheet.Cell(1, index).GetString())
            .ToArray();

        Assert.Equal(
            new[] { "CompanyName", "ContactName", "Phone", "Email", "TaxNumber", "Address", "IsActive" },
            headers);
        Assert.Equal("@", supplierSheet.Column(5).Style.NumberFormat.Format);
    }

    [Fact]
    public async Task PreviewProductImport_MissingName_ShouldReportError()
    {
        await using var harness = await ExcelImportTestHarness.CreateAsync();
        var service = harness.CreateImportService();
        await using var stream = BuildProductWorkbook(
            ["ProductName", "SKU", "Barcode", "CategoryName", "BrandName", "SupplierName", "PurchasePrice", "SalePrice", "VatRate", "CriticalStockLevel", "Description", "IsActive"],
            [string.Empty, "NEW-001", string.Empty, harness.CategoryName, harness.BrandName, harness.SupplierName, 10m, 20m, 20m, 2, "Aciklama", "TRUE"]);

        var preview = await service.PreviewProductImportAsync(stream, "products.xlsx", new ExcelImportOptionsDto());

        Assert.Equal(1, preview.ErrorRows);
        Assert.Contains(preview.Errors, x => x.ColumnName == "ProductName");
    }

    [Fact]
    public async Task PreviewProductImport_DuplicateDatabaseRecordWithoutUpdate_ShouldReportError()
    {
        await using var harness = await ExcelImportTestHarness.CreateAsync();
        var service = harness.CreateImportService();
        await using var stream = BuildProductWorkbook(
            ["ProductName", "SKU", "Barcode", "CategoryName", "BrandName", "SupplierName", "PurchasePrice", "SalePrice", "VatRate", "CriticalStockLevel", "Description", "IsActive"],
            ["Yeni Urun", harness.ExistingSku, string.Empty, harness.CategoryName, harness.BrandName, harness.SupplierName, 10m, 20m, 20m, 2, "Aciklama", "TRUE"]);

        var preview = await service.PreviewProductImportAsync(stream, "products.xlsx", new ExcelImportOptionsDto
        {
            UpdateExisting = false,
            SkipDuplicates = false
        });

        Assert.Equal(1, preview.ErrorRows);
        Assert.Contains(preview.Errors, x => x.ErrorCode == "DUPLICATE_DB");
    }

    [Fact]
    public async Task PreviewProductImport_WithUpdateExisting_ShouldStayValid()
    {
        await using var harness = await ExcelImportTestHarness.CreateAsync();
        var service = harness.CreateImportService();
        await using var stream = BuildProductWorkbook(
            ["ProductName", "SKU", "Barcode", "CategoryName", "BrandName", "SupplierName", "PurchasePrice", "SalePrice", "VatRate", "CriticalStockLevel", "Description", "IsActive"],
            ["Guncel Urun", harness.ExistingSku, harness.ExistingBarcode, harness.CategoryName, harness.BrandName, harness.SupplierName, 15m, 30m, 20m, 3, "Aciklama", "TRUE"]);

        var preview = await service.PreviewProductImportAsync(stream, "products.xlsx", new ExcelImportOptionsDto
        {
            UpdateExisting = true
        });

        Assert.Equal(1, preview.ValidRows);
        Assert.Contains(preview.Rows.Single().Messages, x => x.Contains("guncellenecek", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ExecuteProductImport_DryRun_ShouldNotChangeDatabase()
    {
        await using var harness = await ExcelImportTestHarness.CreateAsync();
        var service = harness.CreateImportService();
        await using var stream = BuildProductWorkbook(
            ["ProductName", "SKU", "Barcode", "CategoryName", "BrandName", "SupplierName", "PurchasePrice", "SalePrice", "VatRate", "CriticalStockLevel", "Description", "IsActive"],
            ["Dry Run Urun", string.Empty, string.Empty, harness.CategoryName, harness.BrandName, harness.SupplierName, 50m, 100m, 20m, 4, "Dry run denemesi", "TRUE"]);

        var preview = await service.PreviewProductImportAsync(stream, "products.xlsx", new ExcelImportOptionsDto());
        var result = await service.ExecuteProductImportAsync(preview.ImportToken, new ExcelImportOptionsDto
        {
            DryRun = true,
            StopOnFirstError = true
        });

        Assert.Equal(1, result.SkippedRows);

        await using var verifyContext = harness.CreateDbContext();
        var exists = await verifyContext.Products.AnyAsync(x => x.Name == "Dry Run Urun");
        Assert.False(exists);
    }

    [Fact]
    public async Task ExecuteProductImport_ShouldCreateProductAndAutoGenerateSkuBarcode()
    {
        await using var harness = await ExcelImportTestHarness.CreateAsync();
        var service = harness.CreateImportService();
        await using var stream = BuildProductWorkbook(
            ["ProductName", "SKU", "Barcode", "CategoryName", "BrandName", "SupplierName", "PurchasePrice", "SalePrice", "VatRate", "CriticalStockLevel", "Description", "IsActive"],
            ["Import Urun", string.Empty, string.Empty, harness.CategoryName, harness.BrandName, harness.SupplierName, 75m, 125m, 20m, 6, "Toplu import", "TRUE"]);

        var preview = await service.PreviewProductImportAsync(stream, "products.xlsx", new ExcelImportOptionsDto());
        var result = await service.ExecuteProductImportAsync(preview.ImportToken, new ExcelImportOptionsDto
        {
            StopOnFirstError = true
        });

        Assert.Equal(1, result.ImportedRows);

        await using var verifyContext = harness.CreateDbContext();
        var product = await verifyContext.Products.SingleAsync(x => x.Name == "Import Urun");
        Assert.False(string.IsNullOrWhiteSpace(product.SKU));
        Assert.False(string.IsNullOrWhiteSpace(product.Barcode));
    }

    [Fact]
    public async Task PreviewSupplierImport_InvalidEmailAndDuplicateInFile_ShouldReportErrors()
    {
        await using var harness = await ExcelImportTestHarness.CreateAsync();
        var service = harness.CreateImportService();
        await using var stream = BuildSupplierWorkbook(
            ["CompanyName", "ContactName", "Phone", "Email", "TaxNumber", "Address", "IsActive"],
            ["Yeni Tedarikci", "Ayse", "0212", "badmail", "000123", "Adres", "TRUE"],
            ["Yeni Tedarikci", "Mehmet", "0213", "valid@test.local", "000124", "Adres", "TRUE"]);

        var preview = await service.PreviewSupplierImportAsync(stream, "suppliers.xlsx", new ExcelImportOptionsDto());

        Assert.Equal(2, preview.ErrorRows);
        Assert.Contains(preview.Errors, x => x.ErrorCode == "INVALID_EMAIL");
        Assert.Contains(preview.Errors, x => x.ErrorCode == "DUPLICATE_IN_FILE");
    }

    [Fact]
    public async Task PreviewSupplierImport_SoftDeletedConflictWithUpdateExisting_ShouldReportError()
    {
        await using var harness = await ExcelImportTestHarness.CreateAsync();
        await harness.CreateDeletedSupplierAsync("Arsiv Tedarikci");
        var service = harness.CreateImportService();
        await using var stream = BuildSupplierWorkbook(
            ["CompanyName", "ContactName", "Phone", "Email", "TaxNumber", "Address", "IsActive"],
            ["Arsiv Tedarikci", "Ayse", "0212", "arsiv@test.local", "000555", "Adres", "TRUE"]);

        var preview = await service.PreviewSupplierImportAsync(stream, "suppliers.xlsx", new ExcelImportOptionsDto
        {
            UpdateExisting = true
        });

        Assert.Equal(1, preview.ErrorRows);
        Assert.Contains(preview.Errors, x => x.ErrorCode == "SOFT_DELETED_CONFLICT");
    }

    [Fact]
    public async Task ExecuteSupplierImport_ShouldCreateAndUpdateSuppliers()
    {
        await using var harness = await ExcelImportTestHarness.CreateAsync();
        var service = harness.CreateImportService();
        await using var stream = BuildSupplierWorkbook(
            ["CompanyName", "ContactName", "Phone", "Email", "TaxNumber", "Address", "IsActive"],
            [harness.SupplierName, "Guncel Kisi", "05550000000", "updated@test.local", "000999", "Yeni adres", "FALSE"],
            ["Yeni Excel Tedarikci", "Yeni Kisi", "02120000001", "new@test.local", "000111", "Yeni adres", "TRUE"]);

        var preview = await service.PreviewSupplierImportAsync(stream, "suppliers.xlsx", new ExcelImportOptionsDto
        {
            UpdateExisting = true
        });
        var result = await service.ExecuteSupplierImportAsync(preview.ImportToken, new ExcelImportOptionsDto
        {
            UpdateExisting = true,
            StopOnFirstError = true
        });

        Assert.Equal(1, result.ImportedRows);
        Assert.Equal(1, result.UpdatedRows);

        await using var verifyContext = harness.CreateDbContext();
        var updated = await verifyContext.Suppliers.SingleAsync(x => x.CompanyName == harness.SupplierName);
        var created = await verifyContext.Suppliers.SingleAsync(x => x.CompanyName == "Yeni Excel Tedarikci");

        Assert.Equal("Guncel Kisi", updated.ContactName);
        Assert.False(updated.IsActive);
        Assert.Equal("000999", updated.TaxNumber);
        Assert.Equal("000111", created.TaxNumber);
    }

    [Fact]
    public async Task ExecuteSupplierImport_DryRun_ShouldNotChangeDatabase()
    {
        await using var harness = await ExcelImportTestHarness.CreateAsync();
        var service = harness.CreateImportService();
        await using var stream = BuildSupplierWorkbook(
            ["CompanyName", "ContactName", "Phone", "Email", "TaxNumber", "Address", "IsActive"],
            ["Dry Run Supplier", "Test", "0212", "dry@test.local", "000200", "Adres", "TRUE"]);

        var preview = await service.PreviewSupplierImportAsync(stream, "suppliers.xlsx", new ExcelImportOptionsDto());
        var result = await service.ExecuteSupplierImportAsync(preview.ImportToken, new ExcelImportOptionsDto
        {
            DryRun = true,
            StopOnFirstError = true
        });

        Assert.Equal(1, result.SkippedRows);

        await using var verifyContext = harness.CreateDbContext();
        Assert.False(await verifyContext.Suppliers.AnyAsync(x => x.CompanyName == "Dry Run Supplier"));
    }

    [Fact]
    public async Task PreviewInitialStockImport_InvalidModeAndQuantity_ShouldReportErrors()
    {
        await using var harness = await ExcelImportTestHarness.CreateAsync();
        var service = harness.CreateImportService();
        await using var stream = BuildInitialStockWorkbook(
            ["SKU", "WarehouseCode", "Quantity", "MovementDate", "ReferenceNo", "Description", "Mode"],
            [harness.ExistingSku, harness.WarehouseCode, 0, DateTime.UtcNow, "REF-1", "Aciklama", "In"],
            [harness.ExistingSku, harness.WarehouseCode, 5, DateTime.UtcNow, "REF-2", "Aciklama", "BadMode"]);

        var preview = await service.PreviewInitialStockImportAsync(stream, "stocks.xlsx", new ExcelImportOptionsDto());

        Assert.Equal(2, preview.ErrorRows);
        Assert.Contains(preview.Errors, x => x.ColumnName == "Quantity");
        Assert.Contains(preview.Errors, x => x.ColumnName == "Mode");
    }

    [Fact]
    public async Task ExecuteInitialStockImport_ShouldCreateMovementAndIncreaseStock()
    {
        await using var harness = await ExcelImportTestHarness.CreateAsync();
        var service = harness.CreateImportService();
        await using var stream = BuildInitialStockWorkbook(
            ["SKU", "WarehouseCode", "Quantity", "MovementDate", "ReferenceNo", "Description", "Mode"],
            [harness.ExistingSku, harness.WarehouseCode, 5, DateTime.UtcNow, "REF-STOCK-1", "Excel girisi", "In"]);

        var preview = await service.PreviewInitialStockImportAsync(stream, "stocks.xlsx", new ExcelImportOptionsDto());
        var result = await service.ExecuteInitialStockImportAsync(preview.ImportToken, new ExcelImportOptionsDto
        {
            StopOnFirstError = true
        });

        Assert.Equal(1, result.ImportedRows);

        await using var verifyContext = harness.CreateDbContext();
        var stock = await verifyContext.Stocks.SingleAsync(x => x.ProductId == harness.ExistingProductId && x.WarehouseId == harness.WarehouseId);
        var movement = await verifyContext.StockMovements.SingleAsync(x => x.ProductId == harness.ExistingProductId && x.WarehouseId == harness.WarehouseId);

        Assert.Equal(5, stock.Quantity);
        Assert.Equal(StockMovementType.In, movement.MovementType);
        Assert.Contains("[IMPORTREF:REF-STOCK-1]", movement.Description ?? string.Empty, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExecuteInitialStockImport_SameTokenTwice_ShouldNotDuplicateMovement()
    {
        await using var harness = await ExcelImportTestHarness.CreateAsync();
        var service = harness.CreateImportService();
        await using var stream = BuildInitialStockWorkbook(
            ["SKU", "WarehouseCode", "Quantity", "MovementDate", "ReferenceNo", "Description", "Mode"],
            [harness.ExistingSku, harness.WarehouseCode, 3, DateTime.UtcNow, "REF-STOCK-2", "Excel girisi", "In"]);

        var preview = await service.PreviewInitialStockImportAsync(stream, "stocks.xlsx", new ExcelImportOptionsDto());
        var first = await service.ExecuteInitialStockImportAsync(preview.ImportToken, new ExcelImportOptionsDto());
        var second = await service.ExecuteInitialStockImportAsync(preview.ImportToken, new ExcelImportOptionsDto());

        Assert.Equal(first.ImportedRows, second.ImportedRows);

        await using var verifyContext = harness.CreateDbContext();
        var movementCount = await verifyContext.StockMovements.CountAsync(x => x.ProductId == harness.ExistingProductId && x.WarehouseId == harness.WarehouseId);
        Assert.Equal(1, movementCount);
    }

    [Fact]
    public async Task ExecuteInitialStockImport_StopOnFirstError_ShouldRollbackAllRows()
    {
        await using var harness = await ExcelImportTestHarness.CreateAsync();
        var service = harness.CreateImportService();
        await using var stream = BuildInitialStockWorkbook(
            ["SKU", "WarehouseCode", "Quantity", "MovementDate", "ReferenceNo", "Description", "Mode"],
            [harness.ExistingSku, harness.WarehouseCode, 5, DateTime.UtcNow, "REF-STOCK-3", "Ilk satir", "In"],
            [harness.ExistingSku, harness.WarehouseCode, 5, DateTime.UtcNow, "REF-STOCK-4", "Ayni hedef", "Adjustment"]);

        var preview = await service.PreviewInitialStockImportAsync(stream, "stocks.xlsx", new ExcelImportOptionsDto());
        var result = await service.ExecuteInitialStockImportAsync(preview.ImportToken, new ExcelImportOptionsDto
        {
            StopOnFirstError = true
        });

        Assert.Equal(1, result.SkippedRows);
        Assert.Equal(0, result.FailedRows);

        await using var verifyContext = harness.CreateDbContext();
        var stockExists = await verifyContext.Stocks.AnyAsync(x => x.ProductId == harness.ExistingProductId && x.WarehouseId == harness.WarehouseId);
        var movementCount = await verifyContext.StockMovements.CountAsync(x => x.ProductId == harness.ExistingProductId && x.WarehouseId == harness.WarehouseId);

        Assert.True(stockExists);
        Assert.Equal(1, movementCount);
    }

    [Fact]
    public async Task ExecuteInitialStockImport_PartialMode_ShouldKeepValidRows()
    {
        await using var harness = await ExcelImportTestHarness.CreateAsync();
        var service = harness.CreateImportService();
        await using var stream = BuildInitialStockWorkbook(
            ["SKU", "WarehouseCode", "Quantity", "MovementDate", "ReferenceNo", "Description", "Mode"],
            [harness.ExistingSku, harness.WarehouseCode, 5, DateTime.UtcNow, "REF-STOCK-5", "Ilk satir", "In"],
            [harness.ExistingSku, harness.WarehouseCode, 5, DateTime.UtcNow, "REF-STOCK-6", "Ayni hedef", "Adjustment"]);

        var preview = await service.PreviewInitialStockImportAsync(stream, "stocks.xlsx", new ExcelImportOptionsDto());
        var result = await service.ExecuteInitialStockImportAsync(preview.ImportToken, new ExcelImportOptionsDto
        {
            StopOnFirstError = false
        });

        Assert.Equal(1, result.ImportedRows);
        Assert.Equal(1, result.SkippedRows);
        Assert.Equal(0, result.FailedRows);

        await using var verifyContext = harness.CreateDbContext();
        var stock = await verifyContext.Stocks.SingleAsync(x => x.ProductId == harness.ExistingProductId && x.WarehouseId == harness.WarehouseId);
        Assert.Equal(5, stock.Quantity);
    }

    [Fact]
    public async Task ExportProductsForImport_ShouldRoundTripPreview()
    {
        await using var harness = await ExcelImportTestHarness.CreateAsync();
        var service = harness.CreateImportService();

        var bytes = await service.ExportProductsForImportAsync();
        await using var stream = new MemoryStream(bytes);

        using (var workbook = new XLWorkbook(new MemoryStream(bytes)))
        {
            Assert.Contains("Products", workbook.Worksheets.Select(x => x.Name));
            Assert.Equal("@", workbook.Worksheet("Products").Column(2).Style.NumberFormat.Format);
        }

        var preview = await service.PreviewProductImportAsync(stream, "products.xlsx", new ExcelImportOptionsDto
        {
            UpdateExisting = true
        });

        Assert.Equal(0, preview.ErrorRows);
        Assert.True(preview.ValidRows >= 1);
        Assert.Contains(preview.Rows, x => x.Messages.Any(m => m.Contains("guncellenecek", StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public async Task ExportCurrentStocksForImport_ShouldUseAdjustmentAndSkipSameQuantity()
    {
        await using var harness = await ExcelImportTestHarness.CreateAsync();
        await harness.SeedStockAsync(7);
        var service = harness.CreateImportService();

        var bytes = await service.ExportCurrentStocksForImportAsync();
        using (var workbook = new XLWorkbook(new MemoryStream(bytes)))
        {
            var stockSheet = workbook.Worksheet("InitialStocks");
            Assert.Equal("Adjustment", stockSheet.Cell(2, 7).GetString());
        }

        await using var stream = new MemoryStream(bytes);
        var preview = await service.PreviewInitialStockImportAsync(stream, "stocks.xlsx", new ExcelImportOptionsDto());
        var result = await service.ExecuteInitialStockImportAsync(preview.ImportToken, new ExcelImportOptionsDto
        {
            StopOnFirstError = false
        });

        Assert.Equal(0, result.ImportedRows);
        Assert.True(result.SkippedRows >= 1);
        Assert.Equal(0, result.FailedRows);

        await using var verifyContext = harness.CreateDbContext();
        var stock = await verifyContext.Stocks.SingleAsync(x => x.ProductId == harness.ExistingProductId && x.WarehouseId == harness.WarehouseId);
        var movementCount = await verifyContext.StockMovements.CountAsync(x => x.ProductId == harness.ExistingProductId && x.WarehouseId == harness.WarehouseId);

        Assert.Equal(7, stock.Quantity);
        Assert.Equal(1, movementCount);
    }

    [Fact]
    public async Task ImportToken_FromAnotherUser_ShouldBeRejected()
    {
        await using var harness = await ExcelImportTestHarness.CreateAsync();
        var ownerService = harness.CreateImportService("owner-user");
        await using var stream = BuildProductWorkbook(
            ["ProductName", "SKU", "Barcode", "CategoryName", "BrandName", "SupplierName", "PurchasePrice", "SalePrice", "VatRate", "CriticalStockLevel", "Description", "IsActive"],
            ["Guvenlik Testi", string.Empty, string.Empty, harness.CategoryName, harness.BrandName, harness.SupplierName, 10m, 20m, 20m, 1, string.Empty, "TRUE"]);

        var preview = await ownerService.PreviewProductImportAsync(stream, "products.xlsx", new ExcelImportOptionsDto());
        var otherUserService = harness.CreateImportService("other-user");

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            otherUserService.ExecuteProductImportAsync(preview.ImportToken, new ExcelImportOptionsDto()));

        Assert.Contains("baska bir kullaniciya ait", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task PreviewProductImport_InvalidExtension_ShouldBeRejected()
    {
        await using var harness = await ExcelImportTestHarness.CreateAsync();
        var service = harness.CreateImportService();
        await using var stream = new MemoryStream([1, 2, 3, 4]);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.PreviewProductImportAsync(stream, "products.csv", new ExcelImportOptionsDto()));

        Assert.Contains(".xlsx", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    private static MemoryStream BuildProductWorkbook(IReadOnlyList<string> headers, params object?[][] rows)
    {
        return BuildWorkbook("Products", headers, rows);
    }

    private static MemoryStream BuildInitialStockWorkbook(IReadOnlyList<string> headers, params object?[][] rows)
    {
        return BuildWorkbook("InitialStocks", headers, rows);
    }

    private static MemoryStream BuildSupplierWorkbook(IReadOnlyList<string> headers, params object?[][] rows)
    {
        return BuildWorkbook("Suppliers", headers, rows);
    }

    private static MemoryStream BuildWorkbook(string sheetName, IReadOnlyList<string> headers, IReadOnlyList<object?[]> rows)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add(sheetName);

        for (var columnIndex = 0; columnIndex < headers.Count; columnIndex++)
        {
            sheet.Cell(1, columnIndex + 1).Value = headers[columnIndex];
        }

        for (var rowIndex = 0; rowIndex < rows.Count; rowIndex++)
        {
            for (var columnIndex = 0; columnIndex < rows[rowIndex].Length; columnIndex++)
            {
                SetCellValue(sheet.Cell(rowIndex + 2, columnIndex + 1), rows[rowIndex][columnIndex]);
            }
        }

        var stream = new MemoryStream();
        workbook.SaveAs(stream);
        stream.Position = 0;
        return stream;
    }

    private static void SetCellValue(IXLCell cell, object? value)
    {
        switch (value)
        {
            case null:
                cell.Value = string.Empty;
                break;
            case string text:
                cell.Value = text;
                break;
            case int intValue:
                cell.Value = intValue;
                break;
            case decimal decimalValue:
                cell.Value = decimalValue;
                break;
            case double doubleValue:
                cell.Value = doubleValue;
                break;
            case bool boolValue:
                cell.Value = boolValue;
                break;
            case DateTime dateValue:
                cell.Value = dateValue;
                break;
            default:
                cell.Value = value.ToString() ?? string.Empty;
                break;
        }
    }

    private sealed class ExcelImportTestHarness : IAsyncDisposable
    {
        private readonly string _databaseName;
        private readonly string _connectionString;
        private readonly MemoryCache _memoryCache;

        private ExcelImportTestHarness(string databaseName, string connectionString)
        {
            _databaseName = databaseName;
            _connectionString = connectionString;
            _memoryCache = new MemoryCache(new MemoryCacheOptions());
        }

        public int ExistingProductId { get; private set; }
        public int WarehouseId { get; private set; }
        public string CategoryName { get; private set; } = string.Empty;
        public string BrandName { get; private set; } = string.Empty;
        public string SupplierName { get; private set; } = string.Empty;
        public string WarehouseCode { get; private set; } = string.Empty;
        public string ExistingSku { get; private set; } = string.Empty;
        public string ExistingBarcode { get; private set; } = string.Empty;

        public static async Task<ExcelImportTestHarness> CreateAsync()
        {
            var builder = new SqlConnectionStringBuilder("Server=localhost\\SQLEXPRESS;Database=master;Trusted_Connection=True;TrustServerCertificate=True;");
            var databaseName = $"StockPilotImportTests_{Guid.NewGuid():N}";
            var connectionString = new SqlConnectionStringBuilder(builder.ConnectionString)
            {
                InitialCatalog = databaseName
            }.ConnectionString;

            var harness = new ExcelImportTestHarness(databaseName, connectionString);
            await harness.InitializeAsync();
            return harness;
        }

        public AppDbContext CreateDbContext()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlServer(_connectionString)
                .Options;

            return new AppDbContext(options);
        }

        public ExcelImportService CreateImportService(string userId = "1")
        {
            var context = CreateDbContext();
            var httpContextAccessor = new HttpContextAccessor
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                    [
                        new Claim(ClaimTypes.NameIdentifier, userId)
                    ], "TestAuth"))
                }
            };
            var auditService = new AuditService(context, httpContextAccessor);
            var workflowService = new WorkflowService(context, httpContextAccessor, auditService, new ServiceCollection().BuildServiceProvider());
            var productService = new ProductService(context, auditService);
            var supplierService = new SupplierService(context, auditService);
            var stockMovementService = new StockMovementService(context, auditService, workflowService);

            return new ExcelImportService(context, productService, supplierService, stockMovementService, _memoryCache, httpContextAccessor, auditService);
        }

        public async Task CreateDeletedSupplierAsync(string companyName)
        {
            await using var context = CreateDbContext();
            context.Suppliers.Add(new Supplier
            {
                CompanyName = companyName,
                IsActive = false,
                IsDeleted = true,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            });
            await context.SaveChangesAsync();
        }

        public async Task SeedStockAsync(int quantity)
        {
            await using var context = CreateDbContext();
            var httpContextAccessor = new HttpContextAccessor { HttpContext = new DefaultHttpContext() };
            var auditService = new AuditService(context, httpContextAccessor);
            var workflowService = new WorkflowService(context, httpContextAccessor, auditService, new ServiceCollection().BuildServiceProvider());
            var stockMovementService = new StockMovementService(context, auditService, workflowService);
            var result = await stockMovementService.CreateAsync(new StockPilot.Application.StockMovements.Dtos.CreateStockMovementDto
            {
                ProductId = ExistingProductId,
                WarehouseId = WarehouseId,
                MovementType = StockMovementType.In,
                Quantity = quantity,
                MovementDate = DateTime.UtcNow,
                ReferenceNo = $"SEED-{Guid.NewGuid():N}"
            });

            if (!result.Succeeded)
            {
                throw new InvalidOperationException(result.Message);
            }
        }

        private async Task InitializeAsync()
        {
            await using var context = CreateDbContext();
            await context.Database.MigrateAsync();

            var category = new Category
            {
                Name = "Banyo",
                Description = "Test kategori",
                IsActive = true,
                CreatedDate = DateTime.UtcNow
            };
            var brand = new Brand
            {
                Name = "Ornek Marka",
                Description = "Test marka",
                IsActive = true,
                CreatedDate = DateTime.UtcNow
            };
            var supplier = new Supplier
            {
                CompanyName = "Ornek Tedarikci",
                ContactName = "Test",
                Email = "tedarikci@test.local",
                IsActive = true,
                CreatedDate = DateTime.UtcNow
            };
            var warehouse = new Warehouse
            {
                Name = "Ana Depo",
                Code = "MAIN",
                IsActive = true,
                CreatedDate = DateTime.UtcNow
            };

            context.Categories.Add(category);
            context.Brands.Add(brand);
            context.Suppliers.Add(supplier);
            context.Warehouses.Add(warehouse);
            await context.SaveChangesAsync();

            var product = new Product
            {
                SKU = "BAN-000001",
                Barcode = "8690000000001",
                Name = "Mevcut Urun",
                CategoryId = category.Id,
                BrandId = brand.Id,
                SupplierId = supplier.Id,
                PurchasePrice = 100,
                SalePrice = 150,
                VatRate = 20,
                CriticalStockLevel = 2,
                IsActive = true,
                CreatedDate = DateTime.UtcNow
            };

            context.Products.Add(product);
            await context.SaveChangesAsync();

            CategoryName = category.Name;
            BrandName = brand.Name;
            SupplierName = supplier.CompanyName;
            WarehouseCode = warehouse.Code;
            WarehouseId = warehouse.Id;
            ExistingProductId = product.Id;
            ExistingSku = product.SKU;
            ExistingBarcode = product.Barcode!;
        }

        public async ValueTask DisposeAsync()
        {
            _memoryCache.Dispose();

            await using var masterConnection = new SqlConnection("Server=localhost\\SQLEXPRESS;Database=master;Trusted_Connection=True;TrustServerCertificate=True;");
            await masterConnection.OpenAsync();
            await using var command = masterConnection.CreateCommand();
            command.CommandText = $@"
IF DB_ID('{_databaseName}') IS NOT NULL
BEGIN
    ALTER DATABASE [{_databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
    DROP DATABASE [{_databaseName}];
END";
            await command.ExecuteNonQueryAsync();
        }
    }
}
