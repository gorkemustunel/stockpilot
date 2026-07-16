namespace StockPilot.Application.Audits.Dtos;

public class AuditActivityDto
{
    public int Id { get; set; }
    public string EntityName { get; set; } = string.Empty;
    public int? EntityId { get; set; }
    public string Action { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public DateTime TimestampUtc { get; set; }
    public bool Success { get; set; }
    public string Icon { get; set; } = "bi bi-activity";
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? DetailUrl { get; set; }
}
