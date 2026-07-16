using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using StockPilot.Application.PurchaseOrders;
using StockPilot.Application.PurchaseOrders.Dtos;
using StockPilot.Application.PurchaseOrders.Services;
using StockPilot.Infrastructure.Persistence;
using StockPilot.Web.Models.PurchaseOrders;

namespace StockPilot.Web.Controllers;

[Authorize(Policy = "RequireWarehouseAccess")]
public class PurchaseOrdersController : Controller
{
    private readonly AppDbContext _context;
    private readonly IPurchaseOrderService _purchaseOrderService;

    public PurchaseOrdersController(IPurchaseOrderService purchaseOrderService, AppDbContext context)
    {
        _purchaseOrderService = purchaseOrderService;
        _context = context;
    }

    public async Task<IActionResult> Index([FromQuery] PurchaseOrderFilterDto filter)
    {
        ViewData["Title"] = "Satin Alma Siparisleri";
        var model = new PurchaseOrderIndexViewModel
        {
            Dashboard = await _purchaseOrderService.GetDashboardMetricsAsync(),
            Filter = filter,
            PurchaseOrders = await _purchaseOrderService.GetPagedAsync(filter),
            Suppliers = await GetSupplierOptionsAsync(),
            Warehouses = await GetWarehouseOptionsAsync(),
            StatusOptions = GetStatusOptions()
        };

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        ViewData["Title"] = "Yeni Satin Alma";
        var model = new PurchaseOrderCreateViewModel();
        model.PurchaseOrder.Items.Add(new CreatePurchaseOrderItemDto());
        await PopulateLookupDataAsync(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(PurchaseOrderCreateViewModel model)
    {
        ViewData["Title"] = "Yeni Satin Alma";
        model.PurchaseOrder.Items ??= [];
        model.PurchaseOrder.Items = model.PurchaseOrder.Items
            .Where(x => x.ProductId > 0 || x.Quantity > 0 || x.UnitPrice > 0)
            .ToList();

        if (model.PurchaseOrder.Items.Count == 0)
        {
            ModelState.AddModelError(string.Empty, "Satin alma siparisinde en az 1 urun olmalidir.");
        }

        if (!ModelState.IsValid)
        {
            if (model.PurchaseOrder.Items.Count == 0)
            {
                model.PurchaseOrder.Items.Add(new CreatePurchaseOrderItemDto());
            }

            await PopulateLookupDataAsync(model);
            return View(model);
        }

        var result = await _purchaseOrderService.CreateAsync(model.PurchaseOrder);
        if (!result.Succeeded)
        {
            AddModelErrors(result);
            if (model.PurchaseOrder.Items.Count == 0)
            {
                model.PurchaseOrder.Items.Add(new CreatePurchaseOrderItemDto());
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
        var purchaseOrder = await _purchaseOrderService.GetForUpdateAsync(id);
        if (purchaseOrder is null)
        {
            var existingPurchaseOrder = await _purchaseOrderService.GetDetailAsync(id);
            if (existingPurchaseOrder is null)
            {
                return NotFound();
            }

            TempData["InfoMessage"] = "Sadece taslak veya onayli satin alma siparisleri duzenlenebilir.";
            return RedirectToAction(nameof(Detail), new { id });
        }

        ViewData["Title"] = "Satin Alma Duzenle";
        var model = new PurchaseOrderEditViewModel
        {
            PurchaseOrder = purchaseOrder
        };
        await PopulateLookupDataAsync(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(PurchaseOrderEditViewModel model)
    {
        ViewData["Title"] = "Satin Alma Duzenle";
        model.PurchaseOrder.Items ??= [];
        model.PurchaseOrder.Items = model.PurchaseOrder.Items
            .Where(x => x.ProductId > 0 || x.Quantity > 0 || x.UnitPrice > 0 || x.Id.HasValue)
            .ToList();

        if (model.PurchaseOrder.Items.Count == 0)
        {
            ModelState.AddModelError(string.Empty, "Satin alma siparisinde en az 1 urun olmalidir.");
        }

        if (!ModelState.IsValid)
        {
            if (model.PurchaseOrder.Items.Count == 0)
            {
                model.PurchaseOrder.Items.Add(new UpdatePurchaseOrderItemDto());
            }

            await PopulateLookupDataAsync(model);
            return View(model);
        }

        var result = await _purchaseOrderService.UpdateAsync(model.PurchaseOrder);
        if (!result.Succeeded)
        {
            AddModelErrors(result);
            if (model.PurchaseOrder.Items.Count == 0)
            {
                model.PurchaseOrder.Items.Add(new UpdatePurchaseOrderItemDto());
            }

            await PopulateLookupDataAsync(model);
            return View(model);
        }

        TempData["SuccessMessage"] = result.Message;
        return RedirectToAction(nameof(Detail), new { id = model.PurchaseOrder.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Detail(int id)
    {
        ViewData["Title"] = "Satin Alma Detay";
        var purchaseOrder = await _purchaseOrderService.GetDetailAsync(id);
        if (purchaseOrder is null)
        {
            return NotFound();
        }

        var parsedStatus = PurchaseOrderStatusWorkflow.ParseCode(purchaseOrder.Status) ?? Domain.Enums.PurchaseOrderStatus.Draft;
        var model = new PurchaseOrderDetailViewModel
        {
            PurchaseOrder = purchaseOrder,
            AllowedTransitions = await _purchaseOrderService.GetAllowedStatusTransitionsAsync(id),
            CanEdit = PurchaseOrderStatusWorkflow.CanEdit(parsedStatus),
            IsReceiptProcessed = await _context.StockMovements
                .AsNoTracking()
                .AnyAsync(x =>
                    x.ReferenceNo == purchaseOrder.PurchaseOrderNumber &&
                    x.WarehouseId == purchaseOrder.WarehouseId &&
                    x.MovementType == Domain.Enums.StockMovementType.In)
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeStatus(ChangePurchaseOrderStatusDto model)
    {
        var result = await _purchaseOrderService.ChangeStatusAsync(model);
        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Message;
        return RedirectToAction(nameof(Detail), new { id = model.PurchaseOrderId });
    }

    private async Task PopulateLookupDataAsync(PurchaseOrderCreateViewModel model)
    {
        model.Suppliers = await GetSupplierOptionsAsync();
        model.Warehouses = await GetWarehouseOptionsAsync();
        model.Products = await GetProductOptionsAsync();
    }

    private async Task PopulateLookupDataAsync(PurchaseOrderEditViewModel model)
    {
        model.Suppliers = await GetSupplierOptionsAsync();
        model.Warehouses = await GetWarehouseOptionsAsync();
        model.Products = await GetProductOptionsAsync();
    }

    private async Task<IReadOnlyList<SelectListItem>> GetSupplierOptionsAsync()
    {
        return await _context.Suppliers
            .AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.CompanyName)
            .Select(x => new SelectListItem
            {
                Value = x.Id.ToString(),
                Text = x.CompanyName
            })
            .ToListAsync();
    }

    private async Task<IReadOnlyList<SelectListItem>> GetWarehouseOptionsAsync()
    {
        return await _context.Warehouses
            .AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.Name)
            .Select(x => new SelectListItem
            {
                Value = x.Id.ToString(),
                Text = x.Name
            })
            .ToListAsync();
    }

    private async Task<IReadOnlyList<SelectListItem>> GetProductOptionsAsync()
    {
        return await _context.Products
            .AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.Name)
            .Select(x => new SelectListItem
            {
                Value = x.Id.ToString(),
                Text = $"{x.SKU} - {x.Name}"
            })
            .ToListAsync();
    }

    private static IReadOnlyList<SelectListItem> GetStatusOptions()
    {
        return PurchaseOrderStatusWorkflow.GetFilterStatuses()
            .Select(x => new SelectListItem
            {
                Value = x.Key,
                Text = x.Value
            })
            .ToList();
    }

    private void AddModelErrors(StockPilot.Shared.Models.OperationResult result)
    {
        if (!string.IsNullOrWhiteSpace(result.Message))
        {
            ModelState.AddModelError(string.Empty, result.Message);
        }

        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(string.Empty, error);
        }
    }
}
