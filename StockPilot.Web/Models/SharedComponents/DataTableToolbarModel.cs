namespace StockPilot.Web.Models.SharedComponents;

public class DataTableToolbarModel
{
    public string FormAction { get; set; } = string.Empty;
    public string SearchTerm { get; set; } = string.Empty;
    public string SearchPlaceholder { get; set; } = string.Empty;
    public string SearchName { get; set; } = "SearchTerm";
    public string SubmitText { get; set; } = "Filtrele";
    public int PageSize { get; set; } = 10;
    public string PageSizeName { get; set; } = "PageSize";
    public IReadOnlyList<int> PageSizeOptions { get; set; } = [10, 20, 50];
    public bool ShowStatusFilter { get; set; }
    public bool? StatusValue { get; set; }
    public string StatusName { get; set; } = "IsActive";
    public string AllStatusText { get; set; } = "Tum Durumlar";
    public string ActiveStatusText { get; set; } = "Aktif";
    public string PassiveStatusText { get; set; } = "Pasif";
}
