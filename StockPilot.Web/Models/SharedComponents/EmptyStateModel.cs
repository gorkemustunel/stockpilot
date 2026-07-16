namespace StockPilot.Web.Models.SharedComponents;

public class EmptyStateModel
{
    public string Icon { get; set; } = "bi bi-inboxes";
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? ActionText { get; set; }
    public string? ActionLink { get; set; }
}
