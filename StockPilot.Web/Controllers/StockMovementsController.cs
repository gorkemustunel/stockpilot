using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using StockPilot.Application.StockMovements.Dtos;
using StockPilot.Application.StockMovements.Services;
using StockPilot.Domain.Enums;
using StockPilot.Infrastructure.Persistence;
using StockPilot.Web.Models.StockMovements;

namespace StockPilot.Web.Controllers;

[Authorize(Policy = "RequireWarehouseAccess")]
public class StockMovementsController : Controller
{
    private readonly IStockMovementService _stockMovementService;
    private readonly AppDbContext _context;

    public StockMovementsController(IStockMovementService stockMovementService, AppDbContext context)
    {
        _stockMovementService = stockMovementService;
        _context = context;
    }

    public async Task<IActionResult> Index([FromQuery] StockMovementFilterDto filter)
    {
        ViewData["Title"] = "Stok Hareketleri";

        var model = new StockMovementIndexViewModel
        {
            Filter = filter,
            Movements = await _stockMovementService.GetPagedAsync(filter)
        };

        await PopulateLookupDataAsync(model);
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Create(int? productId, int? warehouseId, StockMovementType? movementType)
    {
        ViewData["Title"] = "Yeni Stok Hareketi";

        var model = new StockMovementCreateViewModel
        {
            InfoMessage = TempData["InfoMessage"] as string
        };

        if (productId.HasValue)
        {
            model.Movement.ProductId = productId.Value;
        }

        if (warehouseId.HasValue)
        {
            model.Movement.WarehouseId = warehouseId.Value;
        }

        if (movementType.HasValue)
        {
            model.Movement.MovementType = movementType.Value;
        }

        await PopulateLookupDataAsync(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(StockMovementCreateViewModel model)
    {
        ViewData["Title"] = "Yeni Stok Hareketi";

        if (!ModelState.IsValid)
        {
            await PopulateLookupDataAsync(model);
            return View(model);
        }

        var result = await _stockMovementService.CreateAsync(model.Movement);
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
    public async Task<IActionResult> Detail(int id)
    {
        ViewData["Title"] = "Stok Hareketi Detay";

        var model = await _stockMovementService.GetDetailAsync(id);
        if (model is null)
        {
            return NotFound();
        }

        return View(model);
    }

    private async Task PopulateLookupDataAsync(StockMovementCreateViewModel model)
    {
        model.Products = await GetProductListAsync();
        model.Warehouses = await GetWarehouseListAsync();
        model.MovementTypes = GetCreateMovementTypeList();
    }

    private async Task PopulateLookupDataAsync(StockMovementIndexViewModel model)
    {
        model.Products = await GetProductListAsync();
        model.Warehouses = await GetWarehouseListAsync();
        model.MovementTypes = GetAllMovementTypeList();
    }

    private async Task<IReadOnlyList<SelectListItem>> GetProductListAsync()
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

    private async Task<IReadOnlyList<SelectListItem>> GetWarehouseListAsync()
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

    private static IReadOnlyList<SelectListItem> GetCreateMovementTypeList()
    {
        return
        [
            BuildMovementTypeItem(StockMovementType.In),
            BuildMovementTypeItem(StockMovementType.Out),
            BuildMovementTypeItem(StockMovementType.Adjustment),
            BuildMovementTypeItem(StockMovementType.ReturnIn),
            BuildMovementTypeItem(StockMovementType.DamageOut)
        ];
    }

    private static IReadOnlyList<SelectListItem> GetAllMovementTypeList()
    {
        return Enum.GetValues<StockMovementType>()
            .Select(BuildMovementTypeItem)
            .ToList();
    }

    private static SelectListItem BuildMovementTypeItem(StockMovementType movementType)
    {
        return new SelectListItem
        {
            Value = movementType.ToString(),
            Text = movementType.ToString()
        };
    }
}
