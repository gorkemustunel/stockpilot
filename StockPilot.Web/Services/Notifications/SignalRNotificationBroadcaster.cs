using Microsoft.AspNetCore.SignalR;
using StockPilot.Application.Notifications.Services;
using StockPilot.Application.Notifications.Dtos;
using StockPilot.Web.Hubs;

namespace StockPilot.Web.Services.Notifications;

public class SignalRNotificationBroadcaster : INotificationBroadcaster
{
    private readonly IHubContext<NotificationsHub> _hubContext;

    public SignalRNotificationBroadcaster(IHubContext<NotificationsHub> hubContext)
    {
        _hubContext = hubContext;
    }

    public async Task BroadcastAsync(NotificationBroadcastDto broadcast, CancellationToken cancellationToken = default)
    {
        var targets = broadcast.UserIds
            .Where(x => x > 0)
            .Distinct()
            .Select(x => x.ToString())
            .ToArray();

        if (targets.Length == 0)
        {
            return;
        }

        await _hubContext.Clients.Users(targets).SendAsync("notification-update", new
        {
            unreadCountDelta = broadcast.UnreadCountDelta,
            toastTitle = broadcast.ToastTitle,
            toastMessage = broadcast.ToastMessage,
            toastVariant = broadcast.ToastVariant
        }, cancellationToken);
    }
}
