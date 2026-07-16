namespace StockPilot.Application.Notifications.Dtos;

public class NotificationWidgetDto
{
    public int UnreadCount { get; set; }
    public int TotalCount { get; set; }
    public bool HasMore { get; set; }
    public IReadOnlyList<NotificationListDto> Items { get; set; } = [];
}
