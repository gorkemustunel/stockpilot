namespace StockPilot.Web.Models.Reports;

public class ReportsIndexViewModel
{
    public IReadOnlyList<ReportModuleCardViewModel> Cards { get; set; } = [];
}
