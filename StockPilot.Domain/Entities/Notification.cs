using StockPilot.Domain.Common.Entities;
using StockPilot.Domain.Enums;

namespace StockPilot.Domain.Entities;

public class Notification : BaseEntity
{
    public NotificationType Type { get; set; }
    public NotificationPriority Priority { get; set; } = NotificationPriority.Normal;
    public NotificationStatus Status { get; set; } = NotificationStatus.Unread;
    public NotificationChannel Channel { get; set; } = NotificationChannel.InApp;
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string EntityType { get; set; } = string.Empty;
    public int? EntityId { get; set; }
    public string? Recipient { get; set; }
    public string? CreatedBy { get; set; }
    public int? CreatedByUserId { get; set; }
    public DateTime? ReadDate { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public bool IsRead { get; set; }
    public bool IsArchived { get; set; }
    public string? DeepLink { get; set; }

    public ICollection<NotificationRecipient> Recipients { get; set; } = new List<NotificationRecipient>();
}
