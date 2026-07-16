using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using StockPilot.Application.Dashboard.Services;
using StockPilot.Domain.Identity;
using StockPilot.Web.Models.Dashboard;

namespace StockPilot.Web.Controllers;

[Authorize]
public class HomeController : Controller
{
    private readonly IDashboardService _dashboardService;
    private readonly UserManager<ApplicationUser> _userManager;

    public HomeController(
        UserManager<ApplicationUser> userManager,
        IDashboardService dashboardService)
    {
        _userManager = userManager;
        _dashboardService = dashboardService;
    }

    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var user = await _userManager.GetUserAsync(User);
        var roles = user is not null ? await _userManager.GetRolesAsync(user) : [];
        var roleName = roles.FirstOrDefault() ?? "Yetkili Kullanici";

        var summary = await _dashboardService.GetDashboardAsync(
            user?.Id ?? 0,
            user?.FullName ?? "Kullanici",
            roleName,
            cancellationToken);

        var model = new DashboardPageViewModel
        {
            Summary = summary,
            RefreshedAt = DateTime.Now
        };

        return View(model);
    }

    [AllowAnonymous]
    public IActionResult Error()
    {
        return RedirectToAction("Index", "Error", new { statusCode = StatusCodes.Status500InternalServerError });
    }
}
