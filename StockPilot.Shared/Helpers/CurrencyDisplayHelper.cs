namespace StockPilot.Shared.Helpers;

public static class CurrencyDisplayHelper
{
    public static string GetDisplayLabel(string? currencyCode)
    {
        var normalized = string.IsNullOrWhiteSpace(currencyCode)
            ? "TRY"
            : currencyCode.Trim().ToUpperInvariant();

        return normalized switch
        {
            "TRY" => "TL",
            "TL" => "TL",
            "USD" => "USD",
            "EUR" => "EUR",
            "GBP" => "GBP",
            _ => normalized
        };
    }
}
