using StockPilot.Application.Orders.Dtos;

namespace StockPilot.Web.Models.Orders;

public class OrderDetailViewModel
{
    public OrderDetailDto Order { get; set; } = new();
    public IReadOnlyList<OrderStatusTransitionDto> AllowedStatusTransitions { get; set; } = [];
    public bool CanEdit { get; set; }
}
