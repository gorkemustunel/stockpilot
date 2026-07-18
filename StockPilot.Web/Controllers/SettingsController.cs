using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StockPilot.Application.Settings.Dtos;
using StockPilot.Application.Settings.Services;

namespace StockPilot.Web.Controllers;

[Authorize(Policy = "RequireAdmin")]
public class SettingsController : Controller
{
    private readonly ICompanySettingService _companySettingService;

    public SettingsController(ICompanySettingService companySettingService)
    {
        _companySettingService = companySettingService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Ayarlar";
        ViewData["ModuleDescription"] = "Sirket ve sistem varsayimlarini tek merkezden yonetin.";

        var model = await _companySettingService.GetAsync(cancellationToken);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(CompanySettingDto model, CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Ayarlar";
        ViewData["ModuleDescription"] = "Sirket ve sistem varsayimlarini tek merkezden yonetin.";

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _companySettingService.SaveAsync(model, cancellationToken);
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
}
