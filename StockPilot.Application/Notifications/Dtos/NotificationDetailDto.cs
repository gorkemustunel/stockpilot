using StockPilot.Application.Audits.Dtos;
using StockPilot.Application.Workflows.Dtos;
using StockPilot.Domain.Enums;

namespace StockPilot.Application.Notifications.Dtos;

public class NotificationDetailDto
{
    public int Id { get; set; }
    public int NotificationId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string EntityType { get; set; } = string.Empty;
    public int? EntityId { get; set; }
    public NotificationType Type { get; set; }
    public NotificationPriority Priority { get; set; }
    public NotificationStatus Status { get; set; }
    public NotificationChannel Channel { get; set; }
    public DateTime CreatedDate { get; set; }
    public DateTime? ReadDate { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public bool IsRead { get; set; }
    public bool IsArchived { get; set; }
    public string? DeepLink { get; set; }
    public string? CreatedBy { get; set; }
    public string? Recipient { get; set; }
    public string? RelatedEntityUrl { get; set; }
    public IReadOnlyList<AuditActivityDto> AuditTimeline { get; set; } = [];
    public IReadOnlyList<WorkflowTimelineDto> WorkflowTimeline { get; set; } = [];
}
