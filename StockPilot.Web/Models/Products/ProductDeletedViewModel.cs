using Microsoft.AspNetCore.Mvc.Rendering;
using StockPilot.Application.Products.Dtos;
using StockPilot.Shared.Models;

namespace StockPilot.Web.Models.Products;

public class ProductDeletedViewModel
{
    public PagedResult<ProductListDto> Products { get; set; } = new();
    public ProductFilterDto Filter { get; set; } = new();
    public IReadOnlyList<SelectListItem> Categories { get; set; } = [];
    public IReadOnlyList<SelectListItem> Brands { get; set; } = [];
    public IReadOnlyList<SelectListItem> Suppliers { get; set; } = [];
}
