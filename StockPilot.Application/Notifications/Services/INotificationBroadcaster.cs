namespace StockPilot.Application.Notifications.Services;

public interface INotificationBroadcaster
{
    Task BroadcastRefreshAsync(IEnumerable<int> userIds, CancellationToken cancellationToken = default);
}
