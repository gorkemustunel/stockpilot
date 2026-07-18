using System.Collections.Concurrent;
using StockPilot.Application.Dashboard.Services;

namespace StockPilot.Web.Services.Dashboard;

public class DashboardPresenceTracker : IDashboardPresenceTracker
{
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, byte>> _connections = new(StringComparer.Ordinal);

    public int RegisterConnection(string userId, string connectionId)
    {
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(connectionId))
        {
            return GetOnlineUserCount();
        }

        var userConnections = _connections.GetOrAdd(userId, _ => new ConcurrentDictionary<string, byte>(StringComparer.Ordinal));
        userConnections.TryAdd(connectionId, 0);
        return GetOnlineUserCount();
    }

    public int UnregisterConnection(string userId, string connectionId)
    {
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(connectionId))
        {
            return GetOnlineUserCount();
        }

        if (_connections.TryGetValue(userId, out var userConnections))
        {
            userConnections.TryRemove(connectionId, out _);
            if (userConnections.IsEmpty)
            {
                _connections.TryRemove(userId, out _);
            }
        }

        return GetOnlineUserCount();
    }

    public int GetOnlineUserCount()
    {
        return _connections.Count;
    }
}
