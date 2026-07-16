using StockPilot.Application.Imports.Dtos;
using StockPilot.Application.Imports.Enums;

namespace StockPilot.Application.Imports.Services;

public interface IExcelImportService
{
    Task<byte[]> GenerateProductTemplateAsync();
    Task<byte[]> GenerateSupplierTemplateAsync();
    Task<byte[]> GenerateInitialStockTemplateAsync();
    Task<byte[]> ExportProductsForImportAsync(CancellationToken cancellationToken = default);
    Task<byte[]> ExportCurrentStocksForImportAsync(CancellationToken cancellationToken = default);
    Task<ImportPreviewDto> PreviewProductImportAsync(
        Stream fileStream,
        string fileName,
        ExcelImportOptionsDto options,
        CancellationToken cancellationToken = default);
    Task<ImportPreviewDto> PreviewSupplierImportAsync(
        Stream fileStream,
        string fileName,
        ExcelImportOptionsDto options,
        CancellationToken cancellationToken = default);
    Task<ImportPreviewDto> PreviewInitialStockImportAsync(
        Stream fileStream,
        string fileName,
        ExcelImportOptionsDto options,
        CancellationToken cancellationToken = default);
    Task<ImportExecutionResultDto> ExecuteProductImportAsync(
        string importToken,
        ExcelImportOptionsDto options,
        CancellationToken cancellationToken = default);
    Task<ImportExecutionResultDto> ExecuteSupplierImportAsync(
        string importToken,
        ExcelImportOptionsDto options,
        CancellationToken cancellationToken = default);
    Task<ImportExecutionResultDto> ExecuteInitialStockImportAsync(
        string importToken,
        ExcelImportOptionsDto options,
        CancellationToken cancellationToken = default);
    Task<ImportExecutionResultDto?> GetExecutionResultAsync(
        string importToken,
        ImportType importType,
        CancellationToken cancellationToken = default);
}
