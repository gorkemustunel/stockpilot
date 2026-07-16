namespace StockPilot.Web.Models.SharedComponents;

public class PageHeaderActionModel
{
    public string Text { get; set; } = string.Empty;
    public string Link { get; set; } = string.Empty;
    public string Icon { get; set; } = string.Empty;
    public string ButtonClass { get; set; } = "btn btn-dark module-action-btn";
}
