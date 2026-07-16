using Microsoft.AspNetCore.SignalR;
using StockPilot.Application.Notifications.Services;
using StockPilot.Web.Hubs;

namespace StockPilot.Web.Services.Notifications;

public class SignalRNotificationBroadcaster : INotificationBroadcaster
{
    private readonly IHubContext<NotificationsHub> _hubContext;

    public SignalRNotificationBroadcaster(IHubContext<NotificationsHub> hubContext)
    {
        _hubContext = hubContext;
    }

    public async Task BroadcastRefreshAsync(IEnumerable<int> userIds, CancellationToken cancellationToken = default)
    {
        var targets = userIds
            .Where(x => x > 0)
            .Distinct()
            .Select(x => x.ToString())
            .ToArray();

        if (targets.Length == 0)
        {
            return;
        }

        await _hubContext.Clients.Users(targets).SendAsync("notification-refresh", cancellationToken);
    }
}
