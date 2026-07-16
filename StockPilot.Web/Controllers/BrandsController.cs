using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StockPilot.Application.Brands.Dtos;
using StockPilot.Application.Brands.Services;

namespace StockPilot.Web.Controllers;

[Authorize(Policy = "RequireManagerOrAdmin")]
public class BrandsController : Controller
{
    private readonly IBrandService _brandService;

    public BrandsController(IBrandService brandService)
    {
        _brandService = brandService;
    }

    public async Task<IActionResult> Index([FromQuery] BrandFilterDto filter)
    {
        ViewData["Title"] = "Markalar";
        ViewBag.Filter = filter;

        var model = await _brandService.GetPagedAsync(filter);
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Deleted([FromQuery] BrandFilterDto filter)
    {
        ViewData["Title"] = "Silinen Markalar";
        ViewBag.Filter = filter;

        var model = await _brandService.GetDeletedPagedAsync(filter);
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Detail(int id)
    {
        ViewData["Title"] = "Marka Detay";

        var model = await _brandService.GetDetailAsync(id);
        if (model is null)
        {
            return NotFound();
        }

        return View(model);
    }

    [HttpGet]
    public IActionResult Create()
    {
        ViewData["Title"] = "Yeni Marka";
        return View(new CreateBrandDto());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateBrandDto model)
    {
        ViewData["Title"] = "Yeni Marka";

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _brandService.CreateAsync(model);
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
        ViewData["Title"] = "Marka Duzenle";

        var model = await _brandService.GetForUpdateAsync(id);
        if (model is null)
        {
            return NotFound();
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(UpdateBrandDto model)
    {
        ViewData["Title"] = "Marka Duzenle";

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _brandService.UpdateAsync(model);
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
        var result = await _brandService.SoftDeleteAsync(id);

        if (result.Succeeded)
        {
            TempData["SuccessMessage"] = result.Message;
        }
        else
        {
            TempData["ErrorMessage"] = result.Errors.FirstOrDefault()
                ?? result.Message
                ?? "Marka silinemedi.";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Restore(int id)
    {
        var result = await _brandService.RestoreAsync(id);

        if (result.Succeeded)
        {
            TempData["SuccessMessage"] = result.Message;
        }
        else
        {
            TempData["ErrorMessage"] = result.Errors.FirstOrDefault()
                ?? result.Message
                ?? "Marka geri alinamadi.";
        }

        return RedirectToAction(nameof(Deleted));
    }
}
