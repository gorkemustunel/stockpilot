using Microsoft.AspNetCore.Mvc.Rendering;
using StockPilot.Application.Products.Dtos;

namespace StockPilot.Web.Models.Products;

public class ProductCreateViewModel
{
    public CreateProductDto Product { get; set; } = new();
    public IReadOnlyList<SelectListItem> Categories { get; set; } = [];
    public IReadOnlyList<SelectListItem> Brands { get; set; } = [];
    public IReadOnlyList<SelectListItem> Suppliers { get; set; } = [];

    public bool HasLookupData => Categories.Count > 0 && Brands.Count > 0 && Suppliers.Count > 0;
}
