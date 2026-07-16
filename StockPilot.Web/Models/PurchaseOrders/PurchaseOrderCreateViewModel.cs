using Microsoft.AspNetCore.Mvc.Rendering;
using StockPilot.Application.PurchaseOrders.Dtos;

namespace StockPilot.Web.Models.PurchaseOrders;

public class PurchaseOrderCreateViewModel
{
    public CreatePurchaseOrderDto PurchaseOrder { get; set; } = new();
    public IReadOnlyList<SelectListItem> Suppliers { get; set; } = [];
    public IReadOnlyList<SelectListItem> Warehouses { get; set; } = [];
    public IReadOnlyList<SelectListItem> Products { get; set; } = [];
}
