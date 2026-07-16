namespace StockPilot.Web.Models.SharedComponents;

public class PageHeaderModel
{
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? PrimaryButtonText { get; set; }
    public string? PrimaryButtonLink { get; set; }
    public string PrimaryButtonIcon { get; set; } = "bi bi-plus-circle";
    public IReadOnlyList<PageHeaderActionModel> Actions { get; set; } = [];
}
