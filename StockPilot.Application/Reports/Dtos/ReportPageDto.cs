using StockPilot.Shared.Models;

namespace StockPilot.Application.Reports.Dtos;

public class ReportPageDto<T>
{
    public PagedResult<T> Data { get; set; } = new();
    public ReportSummaryDto Summary { get; set; } = new();
    public ReportFilterDto Filter { get; set; } = new();
}
