using StockPilot.Application.Dashboard;
using StockPilot.Shared.Constants;

namespace StockPilot.Web.Models.Dashboard;

public class DashboardPageViewModel
{
    public DashboardSummaryDto Summary { get; set; } = new();
    public DateTime RefreshedAt { get; set; }
    public int OnlineUsersCount => Summary.OnlineUsersCount;

    public bool CanSeeOrders => Summary.RoleName is RoleConstants.Admin or RoleConstants.Manager or RoleConstants.Warehouse or RoleConstants.Sales or RoleConstants.Accounting;
    public bool CanSeeOrderLinks => Summary.RoleName is RoleConstants.Admin or RoleConstants.Manager or RoleConstants.Sales;
    public bool CanSeeStockMovements => Summary.RoleName is RoleConstants.Admin or RoleConstants.Manager or RoleConstants.Warehouse;
    public bool CanSeeCriticalStocks => Summary.RoleName is RoleConstants.Admin or RoleConstants.Manager or RoleConstants.Warehouse;
    public bool CanSeeStockLinks => Summary.RoleName is RoleConstants.Admin or RoleConstants.Manager or RoleConstants.Warehouse;
    public bool CanSeeOrderTrend => true;
    public bool CanSeeStockTrend => Summary.RoleName is RoleConstants.Admin or RoleConstants.Manager or RoleConstants.Warehouse;
    public bool CanSeeAuditCenter => Summary.RoleName is RoleConstants.Admin;
    public bool CanSeeWorkflowCenter => true;
}
