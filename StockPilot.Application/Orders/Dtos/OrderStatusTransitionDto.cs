namespace StockPilot.Application.Orders.Dtos;

public class OrderStatusTransitionDto
{
    public string Status { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public bool IsAllowed { get; set; }
    public string ActionText { get; set; } = string.Empty;
    public string ConfirmMessage { get; set; } = string.Empty;
}
