namespace StockPilot.Application.Dashboard;

public class DashboardChartDeltaDto
{
    public string ChartKey { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public IReadOnlyList<DashboardChartSeriesDeltaDto> SeriesDeltas { get; set; } = [];
}

public class DashboardChartSeriesDeltaDto
{
    public string SeriesLabel { get; set; } = string.Empty;
    public decimal Delta { get; set; }
}
