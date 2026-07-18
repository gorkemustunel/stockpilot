namespace StockPilot.Application.Dashboard;

public class DashboardChartDto
{
    public string Key { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Type { get; set; } = "line";
    public bool Horizontal { get; set; }
    public bool ShowLegend { get; set; } = true;
    public string? CurrencyCode { get; set; }
    public bool HasData { get; set; }
    public string EmptyTitle { get; set; } = "Veri bulunamadi";
    public string EmptyDescription { get; set; } = "Bu grafik icin henüz yeterli veri yok.";
    public IReadOnlyList<string> Labels { get; set; } = [];
    public IReadOnlyList<DashboardChartDatasetDto> Datasets { get; set; } = [];
}

public class DashboardChartDatasetDto
{
    public string Label { get; set; } = string.Empty;
    public IReadOnlyList<decimal> Data { get; set; } = [];
    public string? BackgroundColor { get; set; }
    public IReadOnlyList<string>? BackgroundColors { get; set; }
    public string? BorderColor { get; set; }
    public IReadOnlyList<string>? BorderColors { get; set; }
    public int BorderWidth { get; set; } = 2;
    public bool Fill { get; set; }
    public string? YAxisId { get; set; }
    public double Tension { get; set; } = 0.35;
    public int BorderRadius { get; set; } = 12;
    public string ValueFormat { get; set; } = "number";
}
