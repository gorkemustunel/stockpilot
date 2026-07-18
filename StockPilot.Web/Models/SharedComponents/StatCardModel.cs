namespace StockPilot.Web.Models.SharedComponents;

public class StatCardModel
{
    public string Icon { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Color { get; set; } = "primary";
    public string? DataKey { get; set; }
    public decimal? RawValue { get; set; }
    public string ValueKind { get; set; } = "number";
    public string? CurrencyCode { get; set; }
}
