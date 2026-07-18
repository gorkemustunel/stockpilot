using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using StockPilot.Application.Products.Dtos;
using StockPilot.Application.Products.Services;
using StockPilot.Application.Settings.Services;
using StockPilot.Infrastructure.Persistence;
using StockPilot.Shared.Constants;
using StockPilot.Web.Models.Products;

namespace StockPilot.Web.Controllers;

[Authorize(Roles = $"{RoleConstants.Admin},{RoleConstants.Manager},{RoleConstants.Warehouse},{RoleConstants.Sales}")]
public class ProductsController : Controller
{
    private readonly IProductService _productService;
    private readonly AppDbContext _context;
    private readonly ICompanySettingService _companySettingService;

    public ProductsController(
        IProductService productService,
        AppDbContext context,
        ICompanySettingService companySettingService)
    {
        _productService = productService;
        _context = context;
        _companySettingService = companySettingService;
    }

    public async Task<IActionResult> Index([FromQuery] ProductFilterDto filter)
    {
        ViewData["Title"] = "Urunler";
        ViewBag.Filter = filter;

        var model = await _productService.GetPagedAsync(filter);
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Detail(int id)
    {
        ViewData["Title"] = "Urun Detay";

        var model = await _productService.GetDetailAsync(id);
        if (model is null)
        {
            return NotFound();
        }

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Deleted([FromQuery] ProductFilterDto filter)
    {
        ViewData["Title"] = "Silinen Urunler";

        var products = await _productService.GetDeletedPagedAsync(filter);
        var model = new ProductDeletedViewModel
        {
            Products = products,
            Filter = filter
        };

        await PopulateLookupDataAsync(model);
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        ViewData["Title"] = "Yeni Urun";
        var model = await BuildCreateViewModelAsync();
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ProductCreateViewModel model)
    {
        ViewData["Title"] = "Yeni Urun";

        if (!ModelState.IsValid)
        {
            await PopulateLookupDataAsync(model);
            return View(model);
        }

        var result = await _productService.CreateAsync(model.Product);
        if (!result.Succeeded)
        {
            if (!string.IsNullOrWhiteSpace(result.Message))
            {
                ModelState.AddModelError(string.Empty, result.Message);
            }

            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error);
            }

            await PopulateLookupDataAsync(model);
            return View(model);
        }

        TempData["SuccessMessage"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        ViewData["Title"] = "Urun Duzenle";

        var product = await _productService.GetForUpdateAsync(id);
        if (product is null)
        {
            return NotFound();
        }

        var model = new ProductEditViewModel
        {
            Product = product
        };

        await PopulateLookupDataAsync(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(ProductEditViewModel model)
    {
        ViewData["Title"] = "Urun Duzenle";

        if (!ModelState.IsValid)
        {
            await PopulateLookupDataAsync(model);
            return View(model);
        }

        var result = await _productService.UpdateAsync(model.Product);
        if (!result.Succeeded)
        {
            if (!string.IsNullOrWhiteSpace(result.Message))
            {
                ModelState.AddModelError(string.Empty, result.Message);
            }

            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error);
            }

            await PopulateLookupDataAsync(model);
            return View(model);
        }

        TempData["SuccessMessage"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var result = await _productService.SoftDeleteAsync(id);

        if (result.Succeeded)
        {
            TempData["SuccessMessage"] = result.Message;
        }
        else
        {
            TempData["ErrorMessage"] = result.Errors.FirstOrDefault()
                ?? result.Message
                ?? "Urun silinemedi.";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Restore(int id)
    {
        var result = await _productService.RestoreAsync(id);

        if (result.Succeeded)
        {
            TempData["SuccessMessage"] = result.Message;
        }
        else
        {
            TempData["ErrorMessage"] = result.Errors.FirstOrDefault()
                ?? result.Message
                ?? "Urun geri alinamadi.";
        }

        return RedirectToAction(nameof(Deleted));
    }

    private async Task<ProductCreateViewModel> BuildCreateViewModelAsync()
    {
        var model = new ProductCreateViewModel();
        await PopulateLookupDataAsync(model);
        var settings = await _companySettingService.GetAsync();
        model.Product.VatRate = settings.DefaultVatRate;
        model.Product.CriticalStockLevel = settings.DefaultCriticalStockLevel;
        return model;
    }

    private async Task PopulateLookupDataAsync(ProductCreateViewModel model)
    {
        var (categories, brands, suppliers) = await GetLookupListsAsync();
        model.Categories = categories;
        model.Brands = brands;
        model.Suppliers = suppliers;
    }

    private async Task PopulateLookupDataAsync(ProductEditViewModel model)
    {
        var (categories, brands, suppliers) = await GetLookupListsAsync();
        model.Categories = categories;
        model.Brands = brands;
        model.Suppliers = suppliers;
    }

    private async Task PopulateLookupDataAsync(ProductDeletedViewModel model)
    {
        var (categories, brands, suppliers) = await GetLookupListsAsync();
        model.Categories = categories;
        model.Brands = brands;
        model.Suppliers = suppliers;
    }

    private async Task<(IReadOnlyList<SelectListItem> Categories, IReadOnlyList<SelectListItem> Brands, IReadOnlyList<SelectListItem> Suppliers)> GetLookupListsAsync()
    {
        var categories = await _context.Categories
            .AsNoTracking()
            .OrderBy(x => x.Name)
            .Select(x => new SelectListItem
            {
                Value = x.Id.ToString(),
                Text = x.Name
            })
            .ToListAsync();

        var brands = await _context.Brands
            .AsNoTracking()
            .OrderBy(x => x.Name)
            .Select(x => new SelectListItem
            {
                Value = x.Id.ToString(),
                Text = x.Name
            })
            .ToListAsync();

        var suppliers = await _context.Suppliers
            .AsNoTracking()
            .OrderBy(x => x.CompanyName)
            .Select(x => new SelectListItem
            {
                Value = x.Id.ToString(),
                Text = x.CompanyName
            })
            .ToListAsync();

        return (categories, brands, suppliers);
    }
}
