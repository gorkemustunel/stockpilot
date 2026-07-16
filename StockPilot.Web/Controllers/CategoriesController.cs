using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StockPilot.Application.Categories.Dtos;
using StockPilot.Application.Categories.Services;

namespace StockPilot.Web.Controllers;

[Authorize(Policy = "RequireManagerOrAdmin")]
public class CategoriesController : Controller
{
    private readonly ICategoryService _categoryService;

    public CategoriesController(ICategoryService categoryService)
    {
        _categoryService = categoryService;
    }

    public async Task<IActionResult> Index([FromQuery] CategoryFilterDto filter)
    {
        ViewData["Title"] = "Kategoriler";
        ViewBag.Filter = filter;

        var model = await _categoryService.GetPagedAsync(filter);
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Deleted([FromQuery] CategoryFilterDto filter)
    {
        ViewData["Title"] = "Silinen Kategoriler";
        ViewBag.Filter = filter;

        var model = await _categoryService.GetDeletedPagedAsync(filter);
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Detail(int id)
    {
        ViewData["Title"] = "Kategori Detay";

        var model = await _categoryService.GetDetailAsync(id);
        if (model is null)
        {
            return NotFound();
        }

        return View(model);
    }

    [HttpGet]
    public IActionResult Create()
    {
        ViewData["Title"] = "Yeni Kategori";
        return View(new CreateCategoryDto());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateCategoryDto model)
    {
        ViewData["Title"] = "Yeni Kategori";

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _categoryService.CreateAsync(model);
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
        ViewData["Title"] = "Kategori Duzenle";

        var model = await _categoryService.GetForUpdateAsync(id);
        if (model is null)
        {
            return NotFound();
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(UpdateCategoryDto model)
    {
        ViewData["Title"] = "Kategori Duzenle";

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _categoryService.UpdateAsync(model);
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
        var result = await _categoryService.SoftDeleteAsync(id);

        if (result.Succeeded)
        {
            TempData["SuccessMessage"] = result.Message;
        }
        else
        {
            TempData["ErrorMessage"] = result.Errors.FirstOrDefault()
                ?? result.Message
                ?? "Kategori silinemedi.";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Restore(int id)
    {
        var result = await _categoryService.RestoreAsync(id);

        if (result.Succeeded)
        {
            TempData["SuccessMessage"] = result.Message;
        }
        else
        {
            TempData["ErrorMessage"] = result.Errors.FirstOrDefault()
                ?? result.Message
                ?? "Kategori geri alinamadi.";
        }

        return RedirectToAction(nameof(Deleted));
    }
}
