namespace StockPilot.Application.Notifications.Dtos;

public class NotificationStatsDto
{
    public int UnreadCount { get; set; }
    public int TodayCount { get; set; }
    public int CriticalCount { get; set; }
    public int WorkflowCount { get; set; }
}
