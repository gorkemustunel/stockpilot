using Microsoft.AspNetCore.Mvc.Rendering;
using StockPilot.Application.PurchaseOrders.Dtos;
using StockPilot.Shared.Models;

namespace StockPilot.Web.Models.PurchaseOrders;

public class PurchaseOrderIndexViewModel
{
    public PagedResult<PurchaseOrderListDto> PurchaseOrders { get; set; } = new();
    public PurchaseOrderDashboardDto Dashboard { get; set; } = new();
    public PurchaseOrderFilterDto Filter { get; set; } = new();
    public IReadOnlyList<SelectListItem> Suppliers { get; set; } = [];
    public IReadOnlyList<SelectListItem> Warehouses { get; set; } = [];
    public IReadOnlyList<SelectListItem> StatusOptions { get; set; } = [];
}
