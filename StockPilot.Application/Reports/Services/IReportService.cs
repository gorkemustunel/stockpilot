using StockPilot.Application.Reports.Dtos;

namespace StockPilot.Application.Reports.Services;

public interface IReportService
{
    Task<ReportPageDto<SalesReportRowDto>> GetSalesReportAsync(ReportFilterDto filter);
    Task<ReportPageDto<StockReportRowDto>> GetStockReportAsync(ReportFilterDto filter);
    Task<ReportPageDto<CriticalStockReportRowDto>> GetCriticalStockReportAsync(ReportFilterDto filter);
    Task<ReportPageDto<StockMovementReportRowDto>> GetStockMovementReportAsync(ReportFilterDto filter);
    Task<ReportPageDto<ReturnReportRowDto>> GetReturnReportAsync(ReportFilterDto filter);
    Task<ReportPageDto<ProductPerformanceReportRowDto>> GetProductPerformanceReportAsync(ReportFilterDto filter);
    Task<byte[]> ExportSalesReportAsync(ReportFilterDto filter);
    Task<byte[]> ExportStockReportAsync(ReportFilterDto filter);
    Task<byte[]> ExportCriticalStockReportAsync(ReportFilterDto filter);
    Task<byte[]> ExportStockMovementReportAsync(ReportFilterDto filter);
    Task<byte[]> ExportReturnReportAsync(ReportFilterDto filter);
    Task<byte[]> ExportProductPerformanceReportAsync(ReportFilterDto filter);
}
