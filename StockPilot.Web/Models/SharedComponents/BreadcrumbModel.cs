namespace StockPilot.Web.Models.SharedComponents;

public class BreadcrumbModel
{
    public IReadOnlyList<BreadcrumbItemModel> Items { get; set; } = [];
}
