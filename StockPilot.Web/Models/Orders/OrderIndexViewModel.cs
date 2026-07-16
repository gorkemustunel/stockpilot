using Microsoft.AspNetCore.Mvc.Rendering;
using StockPilot.Application.Orders.Dtos;
using StockPilot.Shared.Models;

namespace StockPilot.Web.Models.Orders;

public class OrderIndexViewModel
{
    public PagedResult<OrderListDto> Orders { get; set; } = new();
    public OrderFilterDto Filter { get; set; } = new();
    public IReadOnlyList<SelectListItem> Statuses { get; set; } = [];
}
