namespace StockPilot.Application.Audits.Dtos;

public class AuditWriteDto
{
    public string EntityName { get; set; } = string.Empty;
    public int? EntityId { get; set; }
    public string Action { get; set; } = string.Empty;
    public bool Success { get; set; } = true;
    public object? OldValues { get; set; }
    public object? NewValues { get; set; }
    public object? AdditionalData { get; set; }
}
