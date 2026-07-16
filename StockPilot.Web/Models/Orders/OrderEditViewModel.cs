using Microsoft.AspNetCore.Mvc.Rendering;
using StockPilot.Application.Orders.Dtos;

namespace StockPilot.Web.Models.Orders;

public class OrderEditViewModel
{
    public UpdateOrderDto Order { get; set; } = new()
    {
        Items = [new UpdateOrderItemDto()]
    };

    public IReadOnlyList<SelectListItem> Products { get; set; } = [];
}
