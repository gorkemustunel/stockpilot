using StockPilot.Application.Dashboard;
using StockPilot.Application.Dashboard.Services;

namespace StockPilot.Infrastructure.Services.Dashboard;

public sealed class NullDashboardBroadcaster : IDashboardBroadcaster
{
    public static readonly NullDashboardBroadcaster Instance = new();

    private NullDashboardBroadcaster()
    {
    }

    public Task BroadcastAsync(DashboardLiveUpdateDto update, CancellationToken cancellationToken = default)
    {
        return Task.CompletedTask;
    }
}
