using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace StockPilot.Web.Controllers;

[Authorize(Policy = "RequireAdmin")]
public class SettingsController : Controller
{
    public IActionResult Index()
    {
        ViewData["Title"] = "Ayarlar";
        ViewData["ModuleDescription"] = "Sistem ayarlari modulu burada gelistirilecek.";
        return View("ModulePlaceholder");
    }
}
