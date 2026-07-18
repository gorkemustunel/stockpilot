namespace StockPilot.Application.Dashboard;

public class BusinessInsightDto
{
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Severity { get; set; } = "Info";
    public string Icon { get; set; } = "bi bi-lightbulb";
    public int Order { get; set; }
    public DateTime CreatedAt { get; set; }
}
