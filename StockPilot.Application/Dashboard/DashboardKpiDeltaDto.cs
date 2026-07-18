namespace StockPilot.Application.Dashboard;

public class DashboardKpiDeltaDto
{
    public string Key { get; set; } = string.Empty;
    public decimal Delta { get; set; }
    public string ValueKind { get; set; } = "number";
    public string? CurrencyCode { get; set; }
    public string? TextValue { get; set; }
}
