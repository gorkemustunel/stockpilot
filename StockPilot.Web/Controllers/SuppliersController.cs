using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StockPilot.Application.Suppliers.Dtos;
using StockPilot.Application.Suppliers.Services;

namespace StockPilot.Web.Controllers;

[Authorize(Policy = "RequireManagerOrAdmin")]
public class SuppliersController : Controller
{
    private readonly ISupplierService _supplierService;

    public SuppliersController(ISupplierService supplierService)
    {
        _supplierService = supplierService;
    }

    public async Task<IActionResult> Index([FromQuery] SupplierFilterDto filter)
    {
        ViewData["Title"] = "Tedarikciler";
        ViewBag.Filter = filter;

        var model = await _supplierService.GetPagedAsync(filter);
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Deleted([FromQuery] SupplierFilterDto filter)
    {
        ViewData["Title"] = "Silinen Tedarikciler";
        ViewBag.Filter = filter;

        var model = await _supplierService.GetDeletedPagedAsync(filter);
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Detail(int id)
    {
        ViewData["Title"] = "Tedarikci Detay";

        var model = await _supplierService.GetDetailAsync(id);
        if (model is null)
        {
            return NotFound();
        }

        return View(model);
    }

    [HttpGet]
    public IActionResult Create()
    {
        ViewData["Title"] = "Yeni Tedarikci";
        return View(new CreateSupplierDto());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateSupplierDto model)
    {
        ViewData["Title"] = "Yeni Tedarikci";

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _supplierService.CreateAsync(model);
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
        ViewData["Title"] = "Tedarikci Duzenle";

        var model = await _supplierService.GetForUpdateAsync(id);
        if (model is null)
        {
            return NotFound();
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(UpdateSupplierDto model)
    {
        ViewData["Title"] = "Tedarikci Duzenle";

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _supplierService.UpdateAsync(model);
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
        var result = await _supplierService.SoftDeleteAsync(id);

        if (result.Succeeded)
        {
            TempData["SuccessMessage"] = result.Message;
        }
        else
        {
            TempData["ErrorMessage"] = result.Errors.FirstOrDefault()
                ?? result.Message
                ?? "Tedarikci silinemedi.";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Restore(int id)
    {
        var result = await _supplierService.RestoreAsync(id);

        if (result.Succeeded)
        {
            TempData["SuccessMessage"] = result.Message;
        }
        else
        {
            TempData["ErrorMessage"] = result.Errors.FirstOrDefault()
                ?? result.Message
                ?? "Tedarikci geri alinamadi.";
        }

        return RedirectToAction(nameof(Deleted));
    }
}
