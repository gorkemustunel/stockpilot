namespace StockPilot.Application.Reports.Dtos;

public class ReportSummaryDto
{
    public int TotalRecords { get; set; }
    public decimal TotalQuantity { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal AverageAmount { get; set; }
    public string? SecondaryMetricTitle { get; set; }
    public decimal SecondaryMetricValue { get; set; }
}
