using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace StockPilot.Shared.Helpers;

public static class CacheKeyHelper
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static string DashboardSummaryPrefix => "dashboard:summary:";
    public static string DashboardInsightsPrefix => "dashboard:insights:";
    public static string DashboardChartsPrefix => "dashboard:charts:";
    public static string DashboardMonitoringPrefix => "dashboard:monitoring:";
    public static string ProductsListPrefix => "products:list:";
    public static string StockListPrefix => "inventory:list:";
    public static string InventoryCriticalPrefix => "inventory:critical";
    public static string OrdersListPrefix => "orders:list:";
    public static string PurchaseOrdersListPrefix => "purchase-orders:list:";
    public static string ReturnsListPrefix => "returns:list:";
    public static string NotificationsPrefix => "notifications:";
    public static string SettingsPrefix => "settings:";
    public static string ReportsPrefix => "reports:";
    public static string ForecastPrefix => "forecasts:";

    public static string DashboardSummaryKey(int companyId, int userId, string roleName)
        => $"dashboard:summary:{companyId}:{NormalizeSegment(roleName)}:{userId}";

    public static string DashboardInsightsKey(int companyId, string roleName)
        => $"dashboard:insights:{companyId}:{NormalizeSegment(roleName)}";

    public static string DashboardChartsKey(int companyId, string roleName)
        => $"dashboard:charts:{companyId}:{NormalizeSegment(roleName)}";

    public static string DashboardMonitoringKey(int companyId)
        => $"dashboard:monitoring:{companyId}";

    public static string ProductsListKey(int page, string filterKey)
        => $"products:list:{page}:{NormalizeSegment(filterKey)}";

    public static string StockListKey(int page, string filterKey)
        => $"inventory:list:{page}:{NormalizeSegment(filterKey)}";

    public static string InventoryCriticalKey()
        => "inventory:critical";

    public static string SettingsCompanyKey()
        => "settings:company";

    public static string ReportsKey(string reportName, string filterKey)
        => $"reports:{NormalizeSegment(reportName)}:{NormalizeSegment(filterKey)}";

    public static string ForecastSummaryKey(string filterKey)
        => $"forecasts:summary:{NormalizeSegment(filterKey)}";

    public static string ForecastListKey(string filterKey)
        => $"forecasts:list:{NormalizeSegment(filterKey)}";

    public static string ForecastRecommendationsKey(string filterKey)
        => $"forecasts:recommendations:{NormalizeSegment(filterKey)}";

    public static string ForecastSnapshotKey(string filterKey)
        => $"forecasts:snapshot:{NormalizeSegment(filterKey)}";

    public static string ForecastProductKey(int productId, int? warehouseId)
        => $"forecasts:product:{productId}:{(warehouseId.HasValue ? warehouseId.Value.ToString(CultureInfo.InvariantCulture) : "all")}";

    public static string BuildFilterKey<T>(T filter)
    {
        var json = JsonSerializer.Serialize(filter, JsonOptions);
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(json));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    public static string NormalizeSegment(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "all";
        }

        var normalized = value.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(normalized.Length);

        foreach (var ch in normalized)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(ch);
            if (category == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            builder.Append(char.IsLetterOrDigit(ch) ? ch : '-');
        }

        return builder
            .ToString()
            .Trim('-')
            .Replace("--", "-", StringComparison.Ordinal);
    }
}
