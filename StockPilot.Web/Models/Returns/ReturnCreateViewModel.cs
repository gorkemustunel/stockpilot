using Microsoft.AspNetCore.Mvc.Rendering;
using StockPilot.Application.Returns.Dtos;

namespace StockPilot.Web.Models.Returns;

public class ReturnCreateViewModel
{
    public CreateReturnDto Return { get; set; } = new()
    {
        Items = []
    };

    public IReadOnlyList<SelectListItem> DeliveredOrders { get; set; } = [];
    public IReadOnlyList<ReturnOrderLookupViewModel> OrderCatalog { get; set; } = [];
    public bool HasDeliveredOrders => DeliveredOrders.Count > 0;
}

public class ReturnOrderLookupViewModel
{
    public int OrderId { get; set; }
    public string OrderNo { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public IReadOnlyList<ReturnOrderItemLookupViewModel> Items { get; set; } = [];
}

public class ReturnOrderItemLookupViewModel
{
    public int OrderItemId { get; set; }
    public int ProductId { get; set; }
    public string SKU { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public int OrderedQuantity { get; set; }
    public bool ProductDeleted { get; set; }
}
