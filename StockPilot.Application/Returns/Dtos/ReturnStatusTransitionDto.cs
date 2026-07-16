using StockPilot.Domain.Enums;

namespace StockPilot.Application.Returns.Dtos;

public class ReturnStatusTransitionDto
{
    public ReturnStatus Status { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public bool IsAllowed { get; set; }
}
