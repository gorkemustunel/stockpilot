using Microsoft.AspNetCore.Mvc.Rendering;
using StockPilot.Application.Orders.Dtos;

namespace StockPilot.Web.Models.Orders;

public class OrderCreateViewModel
{
    public CreateOrderDto Order { get; set; } = new()
    {
        OrderItems = [new CreateOrderItemDto()]
    };

    public IReadOnlyList<SelectListItem> Products { get; set; } = [];
}
