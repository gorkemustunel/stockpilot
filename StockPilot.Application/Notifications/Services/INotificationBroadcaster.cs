using StockPilot.Application.Notifications.Dtos;

namespace StockPilot.Application.Notifications.Services;

public interface INotificationBroadcaster
{
    Task BroadcastAsync(NotificationBroadcastDto broadcast, CancellationToken cancellationToken = default);
}
