using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using StockPilot.Application.Stocks.Dtos;
using StockPilot.Application.Stocks.Services;
using StockPilot.Domain.Enums;
using StockPilot.Infrastructure.Persistence;

namespace StockPilot.Web.Controllers;

[Authorize(Policy = "RequireWarehouseAccess")]
public class StocksController : Controller
{
    private readonly IStockService _stockService;
    private readonly AppDbContext _context;

    public StocksController(IStockService stockService, AppDbContext context)
    {
        _stockService = stockService;
        _context = context;
    }

    public async Task<IActionResult> Index([FromQuery] StockFilterDto filter)
    {
        ViewData["Title"] = "Stoklar";
        ViewBag.Filter = filter;
        ViewBag.Warehouses = await GetWarehouseListAsync();

        var model = await _stockService.GetPagedAsync(filter);
        return View(model);
    }

    [HttpGet]
    public IActionResult Create()
    {
        TempData["InfoMessage"] = "Stok kaydi dogrudan acilmaz. Lutfen stok girisi hareketi olusturun.";
        return RedirectToAction("Create", "StockMovements", new { movementType = StockMovementType.In });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Create(object? _)
    {
        TempData["InfoMessage"] = "Stok kaydi dogrudan acilmaz. Lutfen stok girisi hareketi olusturun.";
        return RedirectToAction("Create", "StockMovements", new { movementType = StockMovementType.In });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var stockInfo = await _context.Stocks
            .AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new
            {
                x.ProductId,
                x.WarehouseId
            })
            .FirstOrDefaultAsync();

        if (stockInfo is null)
        {
            return NotFound();
        }

        TempData["InfoMessage"] = "Stok miktari dogrudan duzenlenemez. Lutfen stok duzeltme hareketi olusturun.";
        return RedirectToAction("Create", "StockMovements", new
        {
            productId = stockInfo.ProductId,
            warehouseId = stockInfo.WarehouseId,
            movementType = StockMovementType.Adjustment
        });
    }

    [HttpPost]
    [ActionName("Edit")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditPost(int id)
    {
        var stockInfo = await _context.Stocks
            .AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new
            {
                x.ProductId,
                x.WarehouseId
            })
            .FirstOrDefaultAsync();

        if (stockInfo is null)
        {
            return NotFound();
        }

        TempData["InfoMessage"] = "Stok miktari dogrudan duzenlenemez. Lutfen stok duzeltme hareketi olusturun.";
        return RedirectToAction("Create", "StockMovements", new
        {
            productId = stockInfo.ProductId,
            warehouseId = stockInfo.WarehouseId,
            movementType = StockMovementType.Adjustment
        });
    }

    [HttpGet]
    public async Task<IActionResult> Detail(int id)
    {
        ViewData["Title"] = "Stok Detay";

        var model = await _stockService.GetDetailAsync(id);
        if (model is null)
        {
            return NotFound();
        }

        return View(model);
    }

    private async Task<IReadOnlyList<SelectListItem>> GetWarehouseListAsync()
    {
        return await _context.Warehouses
            .AsNoTracking()
            .OrderBy(x => x.Name)
            .Select(x => new SelectListItem
            {
                Value = x.Id.ToString(),
                Text = x.Name
            })
            .ToListAsync();
    }
}
