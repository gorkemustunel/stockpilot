using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StockPilot.Application.Warehouses.Dtos;
using StockPilot.Application.Warehouses.Services;

namespace StockPilot.Web.Controllers;

[Authorize(Policy = "RequireWarehouseAccess")]
public class WarehousesController : Controller
{
    private readonly IWarehouseService _warehouseService;

    public WarehousesController(IWarehouseService warehouseService)
    {
        _warehouseService = warehouseService;
    }

    public async Task<IActionResult> Index([FromQuery] WarehouseFilterDto filter)
    {
        ViewData["Title"] = "Depolar";
        ViewBag.Filter = filter;

        var model = await _warehouseService.GetPagedAsync(filter);
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Deleted([FromQuery] WarehouseFilterDto filter)
    {
        ViewData["Title"] = "Silinen Depolar";
        ViewBag.Filter = filter;

        var model = await _warehouseService.GetDeletedPagedAsync(filter);
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Detail(int id)
    {
        ViewData["Title"] = "Depo Detay";

        var model = await _warehouseService.GetDetailAsync(id);
        if (model is null)
        {
            return NotFound();
        }

        return View(model);
    }

    [HttpGet]
    public IActionResult Create()
    {
        ViewData["Title"] = "Yeni Depo";
        return View(new CreateWarehouseDto());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateWarehouseDto model)
    {
        ViewData["Title"] = "Yeni Depo";

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _warehouseService.CreateAsync(model);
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

            return View(model);
        }

        TempData["SuccessMessage"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        ViewData["Title"] = "Depo Duzenle";

        var model = await _warehouseService.GetForUpdateAsync(id);
        if (model is null)
        {
            return NotFound();
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(UpdateWarehouseDto model)
    {
        ViewData["Title"] = "Depo Duzenle";

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _warehouseService.UpdateAsync(model);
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

            return View(model);
        }

        TempData["SuccessMessage"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var result = await _warehouseService.SoftDeleteAsync(id);

        if (result.Succeeded)
        {
            TempData["SuccessMessage"] = result.Message;
        }
        else
        {
            TempData["ErrorMessage"] = result.Errors.FirstOrDefault()
                ?? result.Message
                ?? "Depo silinemedi.";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Restore(int id)
    {
        var result = await _warehouseService.RestoreAsync(id);

        if (result.Succeeded)
        {
            TempData["SuccessMessage"] = result.Message;
        }
        else
        {
            TempData["ErrorMessage"] = result.Errors.FirstOrDefault()
                ?? result.Message
                ?? "Depo geri alinamadi.";
        }

        return RedirectToAction(nameof(Deleted));
    }
}
