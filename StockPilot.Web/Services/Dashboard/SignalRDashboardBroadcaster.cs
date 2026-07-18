using Microsoft.AspNetCore.SignalR;
using StockPilot.Application.Dashboard;
using StockPilot.Application.Dashboard.Services;
using StockPilot.Web.Hubs;

namespace StockPilot.Web.Services.Dashboard;

public class SignalRDashboardBroadcaster : IDashboardBroadcaster
{
    private readonly IHubContext<DashboardHub> _hubContext;

    public SignalRDashboardBroadcaster(IHubContext<DashboardHub> hubContext)
    {
        _hubContext = hubContext;
    }

    public async Task BroadcastAsync(DashboardLiveUpdateDto update, CancellationToken cancellationToken = default)
    {
        await _hubContext.Clients.All.SendAsync("dashboard-update", update, cancellationToken);
    }
}
