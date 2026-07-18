namespace StockPilot.Application.Dashboard;

public class DashboardKpiDto
{
    public string Key { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Value { get; set; } = "0";
    public string Description { get; set; } = string.Empty;
    public string Icon { get; set; } = string.Empty;
    public decimal? NumericValue { get; set; }
    public string ValueKind { get; set; } = "number";
    public string? CurrencyCode { get; set; }
    public string? TrendText { get; set; }
    public string? TrendDirection { get; set; }
    public string? ActionController { get; set; }
    public string? ActionName { get; set; }
}
