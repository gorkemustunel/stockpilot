using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using StockPilot.Application.Dashboard;
using StockPilot.Application.Dashboard.Services;

namespace StockPilot.Web.Hubs;

[Authorize]
public class DashboardHub : Hub
{
    private readonly IDashboardBroadcaster _dashboardBroadcaster;
    private readonly IDashboardPresenceTracker _presenceTracker;

    public DashboardHub(IDashboardBroadcaster dashboardBroadcaster, IDashboardPresenceTracker presenceTracker)
    {
        _dashboardBroadcaster = dashboardBroadcaster;
        _presenceTracker = presenceTracker;
    }

    public override async Task OnConnectedAsync()
    {
        var userId = GetUserId();
        if (!string.IsNullOrWhiteSpace(userId))
        {
            var onlineCount = _presenceTracker.RegisterConnection(userId, Context.ConnectionId);
            await _dashboardBroadcaster.BroadcastAsync(new DashboardLiveUpdateDto
            {
                EventType = "presence",
                OnlineUsersCount = onlineCount
            });
        }

        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var userId = GetUserId();
        if (!string.IsNullOrWhiteSpace(userId))
        {
            var onlineCount = _presenceTracker.UnregisterConnection(userId, Context.ConnectionId);
            await _dashboardBroadcaster.BroadcastAsync(new DashboardLiveUpdateDto
            {
                EventType = "presence",
                OnlineUsersCount = onlineCount
            });
        }

        await base.OnDisconnectedAsync(exception);
    }

    private string? GetUserId()
    {
        return Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);
    }
}
