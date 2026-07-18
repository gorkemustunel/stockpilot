namespace StockPilot.Application.Dashboard.Services;

public interface IDashboardPresenceTracker
{
    int RegisterConnection(string userId, string connectionId);
    int UnregisterConnection(string userId, string connectionId);
    int GetOnlineUserCount();
}
