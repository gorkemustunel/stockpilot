using StockPilot.Domain.Common.Entities;
using StockPilot.Domain.Identity;

namespace StockPilot.Domain.Entities;

public class NotificationRecipient : BaseEntity
{
    public int NotificationId { get; set; }
    public int ApplicationUserId { get; set; }
    public bool IsRead { get; set; }
    public DateTime? ReadDate { get; set; }
    public bool IsArchived { get; set; }
    public DateTime? ArchivedDate { get; set; }

    public Notification Notification { get; set; } = null!;
    public ApplicationUser ApplicationUser { get; set; } = null!;
}
