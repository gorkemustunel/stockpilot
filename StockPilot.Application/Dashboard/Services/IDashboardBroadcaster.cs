namespace StockPilot.Application.Dashboard.Services;

public interface IDashboardBroadcaster
{
    Task BroadcastAsync(DashboardLiveUpdateDto update, CancellationToken cancellationToken = default);
}
