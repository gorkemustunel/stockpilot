namespace StockPilot.Application.Common.Models;

public class CurrentUserContextDto
{
    public int? UserId { get; set; }
    public string UserName { get; set; } = "System";
    public string RoleName { get; set; } = "System";
    public string CorrelationId { get; set; } = string.Empty;
}
