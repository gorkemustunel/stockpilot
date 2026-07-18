namespace StockPilot.Application.Notifications.Dtos;

public class NotificationBroadcastDto
{
    public IReadOnlyCollection<int> UserIds { get; set; } = [];
    public int UnreadCountDelta { get; set; }
    public string? ToastTitle { get; set; }
    public string? ToastMessage { get; set; }
    public string ToastVariant { get; set; } = "info";
}
