namespace StockPilot.Web.Models.Dashboard;

public class DashboardViewModel
{
    public string FullName { get; set; } = string.Empty;
    public string RoleName { get; set; } = string.Empty;
    public string WelcomeTitle { get; set; } = string.Empty;
    public string WelcomeDescription { get; set; } = string.Empty;
    public IReadOnlyList<KpiCardViewModel> KpiCards { get; set; } = [];
    public IReadOnlyList<QuickActionViewModel> QuickActions { get; set; } = [];
}
