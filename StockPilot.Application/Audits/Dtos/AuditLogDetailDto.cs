namespace StockPilot.Application.Audits.Dtos;

public class AuditLogDetailDto
{
    public int Id { get; set; }
    public string EntityName { get; set; } = string.Empty;
    public int? EntityId { get; set; }
    public string Action { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public DateTime TimestampUtc { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public string? OldValuesJson { get; set; }
    public string? NewValuesJson { get; set; }
    public string? AdditionalDataJson { get; set; }
    public bool Success { get; set; }
    public string? CorrelationId { get; set; }
    public string Summary { get; set; } = string.Empty;
    public string? DetailUrl { get; set; }
}
