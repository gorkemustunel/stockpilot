using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using StockPilot.Application.GlobalSearch.Services;
using StockPilot.Shared.Constants;

namespace StockPilot.Web.Controllers;

[Authorize]
[Route("[controller]")]
public class GlobalSearchController : Controller
{
    private readonly IGlobalSearchService _globalSearchService;

    public GlobalSearchController(IGlobalSearchService globalSearchService)
    {
        _globalSearchService = globalSearchService;
    }

    [HttpGet("Search")]
    public async Task<IActionResult> Search([FromQuery] string? q, [FromQuery] int maxResultsPerGroup = 5, CancellationToken cancellationToken = default)
    {
        var query = (q ?? string.Empty).Trim();
        if (query.Length < 2)
        {
            return BadRequest(new { message = "Arama icin en az 2 karakter girilmelidir." });
        }

        if (query.Length > 100)
        {
            return BadRequest(new { message = "Arama sorgusu en fazla 100 karakter olabilir." });
        }

        var response = await _globalSearchService.SearchAsync(
            query,
            GetCurrentUserId(),
            GetCurrentRoleName(),
            Math.Clamp(maxResultsPerGroup, 1, 10),
            cancellationToken);

        return Json(response);
    }

    [HttpGet("QuickActions")]
    public async Task<IActionResult> QuickActions(CancellationToken cancellationToken = default)
    {
        var response = await _globalSearchService.SearchAsync(string.Empty, GetCurrentUserId(), GetCurrentRoleName(), 5, cancellationToken);
        return Json(new { quickActions = response.QuickActions });
    }

    private int GetCurrentUserId()
    {
        var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(userIdValue, out var userId) ? userId : 0;
    }

    private string GetCurrentRoleName()
    {
        if (User.IsInRole(RoleConstants.Admin))
        {
            return RoleConstants.Admin;
        }

        if (User.IsInRole(RoleConstants.Manager))
        {
            return RoleConstants.Manager;
        }

        if (User.IsInRole(RoleConstants.Warehouse))
        {
            return RoleConstants.Warehouse;
        }

        if (User.IsInRole(RoleConstants.Sales))
        {
            return RoleConstants.Sales;
        }

        if (User.IsInRole(RoleConstants.Accounting))
        {
            return RoleConstants.Accounting;
        }

        return string.Empty;
    }
}
