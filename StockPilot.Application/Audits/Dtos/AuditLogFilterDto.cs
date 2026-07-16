namespace StockPilot.Application.Audits.Dtos;

public class AuditLogFilterDto
{
    public string? SearchTerm { get; set; }
    public string? EntityName { get; set; }
    public string? Action { get; set; }
    public string? UserName { get; set; }
    public string? Role { get; set; }
    public bool? Success { get; set; }
    public DateTime? DateFrom { get; set; }
    public DateTime? DateTo { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}
