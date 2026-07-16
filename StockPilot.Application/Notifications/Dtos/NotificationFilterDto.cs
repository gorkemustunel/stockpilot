using StockPilot.Domain.Enums;

namespace StockPilot.Application.Notifications.Dtos;

public class NotificationFilterDto
{
    public string? SearchTerm { get; set; }
    public NotificationStatus? Status { get; set; }
    public NotificationPriority? Priority { get; set; }
    public NotificationType? Type { get; set; }
    public DateTime? DateFrom { get; set; }
    public DateTime? DateTo { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
