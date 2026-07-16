namespace StockPilot.Web.Models.SharedComponents;

public class ConfirmModalModel
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string ConfirmText { get; set; } = "Onayla";
    public string ConfirmButtonClass { get; set; } = "btn btn-danger";
    public string CancelText { get; set; } = "Vazgec";
    public string FormAction { get; set; } = string.Empty;
    public IReadOnlyDictionary<string, string> HiddenInputs { get; set; } = new Dictionary<string, string>();
}
