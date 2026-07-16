namespace StockPilot.Web.Models.SharedComponents;

public class BreadcrumbItemModel
{
    public string Text { get; set; } = string.Empty;
    public string? Controller { get; set; }
    public string? Action { get; set; }
    public bool IsActive { get; set; }
}
