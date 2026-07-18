using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using StockPilot.Application.InventoryForecasts.Dtos;
using StockPilot.Application.InventoryForecasts.Services;
using StockPilot.Infrastructure.Persistence;
using StockPilot.Shared.Constants;
using StockPilot.Web.Models.Forecasts;

namespace StockPilot.Web.Controllers;

[Authorize(Roles = $"{RoleConstants.Admin},{RoleConstants.Manager},{RoleConstants.Warehouse},{RoleConstants.Accounting},{RoleConstants.Sales}")]
public class ForecastsController : Controller
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly IInventoryForecastService _forecastService;
    private readonly AppDbContext _context;

    public ForecastsController(IInventoryForecastService forecastService, AppDbContext context)
    {
        _forecastService = forecastService;
        _context = context;
    }

    public async Task<IActionResult> Index([FromQuery] ForecastFilterDto filter, CancellationToken cancellationToken)
    {
        return View(await BuildPageAsync(
            title: "Forecast Dashboard",
            description: "Gecmis satis ve stok hareketlerine gore tahminleri, riskleri ve yeniden siparis onerilerini takip edin.",
            filter,
            cancellationToken,
            showRecommendationsOnly: false));
    }

    public async Task<IActionResult> Products([FromQuery] ForecastFilterDto filter, CancellationToken cancellationToken)
    {
        return View("Index", await BuildPageAsync(
            title: "Urun Tahminleri",
            description: "Urun ve depo bazinda tahminleri filtreleyerek inceleyin.",
            filter,
            cancellationToken,
            showRecommendationsOnly: false));
    }

    public async Task<IActionResult> ReorderRecommendations([FromQuery] ForecastFilterDto filter, CancellationToken cancellationToken)
    {
        return View("Index", await BuildPageAsync(
            title: "Yeniden Siparis Onerileri",
            description: "Stok tukenme riski tasiyan urunler icin onerilen siparis miktarlarini takip edin.",
            filter,
            cancellationToken,
            showRecommendationsOnly: true));
    }

    [HttpGet("Forecasts/Detail/{productId:int}")]
    public async Task<IActionResult> Detail(int productId, int? warehouseId, CancellationToken cancellationToken)
    {
        var forecast = await _forecastService.GetProductForecastAsync(productId, warehouseId, cancellationToken);
        if (forecast is null)
        {
            return NotFound();
        }

        ViewData["Title"] = "Urun Tahmin Detayi";
        var model = new ForecastDetailViewModel
        {
            Forecast = forecast,
            CanSeeCost = CanSeeCost()
        };

        return View(model);
    }

    private async Task<ForecastPageViewModel> BuildPageAsync(
        string title,
        string description,
        ForecastFilterDto filter,
        CancellationToken cancellationToken,
        bool showRecommendationsOnly)
    {
        var summary = await _forecastService.GetSummaryAsync(filter, cancellationToken);
        var forecasts = showRecommendationsOnly
            ? await _forecastService.GetReorderRecommendationsAsync(filter, cancellationToken)
            : await _forecastService.GetForecastsAsync(filter, cancellationToken);
        var snapshot = await _forecastService.GetForecastSnapshotAsync(filter, cancellationToken);
        var warehouses = await _context.Warehouses
            .AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.Name)
            .Select(x => new SelectListItem(x.Name, x.Id.ToString(), x.Id == filter.WarehouseId))
            .ToListAsync(cancellationToken);

        var categories = await _context.Categories
            .AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.Name)
            .Select(x => new SelectListItem(x.Name, x.Id.ToString(), x.Id == filter.CategoryId))
            .ToListAsync(cancellationToken);

        var chartPayload = BuildChartPayload(snapshot);

        ViewData["Title"] = title;
        return new ForecastPageViewModel
        {
            Title = title,
            Description = description,
            Summary = summary,
            Forecasts = forecasts,
            Filter = filter,
            Snapshot = snapshot,
            ChartDataJson = JsonSerializer.Serialize(chartPayload, JsonOptions),
            CanSeeCost = CanSeeCost(),
            ShowRecommendationsOnly = showRecommendationsOnly,
            Warehouses = warehouses,
            Categories = categories
        };
    }

    private bool CanSeeCost()
    {
        return User.IsInRole(RoleConstants.Admin) ||
               User.IsInRole(RoleConstants.Manager) ||
               User.IsInRole(RoleConstants.Accounting);
    }

    private static object BuildChartPayload(IReadOnlyList<InventoryForecastDto> snapshot)
    {
        var stockoutBuckets = new[]
        {
            new { Label = "0-7 gun", Count = snapshot.Count(x => x.Severity == "Critical" || (x.Severity != "NoDemand" && x.ForecastedDaysUntilStockout <= 7)) },
            new { Label = "8-30 gun", Count = snapshot.Count(x => x.Severity != "NoDemand" && x.ForecastedDaysUntilStockout > 7 && x.ForecastedDaysUntilStockout <= 30) },
            new { Label = "30+ gun", Count = snapshot.Count(x => x.Severity != "NoDemand" && x.ForecastedDaysUntilStockout > 30) }
        };

        var trendBuckets = new[]
        {
            new { Label = "Artan", Count = snapshot.Count(x => x.DemandTrend == "Increasing") },
            new { Label = "Azalan", Count = snapshot.Count(x => x.DemandTrend == "Decreasing") },
            new { Label = "Sabit", Count = snapshot.Count(x => x.DemandTrend == "Stable") },
            new { Label = "Yetersiz", Count = snapshot.Count(x => x.DemandTrend == "InsufficientData") }
        };

        var warehouseRisk = snapshot
            .Where(x => x.Severity is "Critical" or "Warning" or "Info")
            .GroupBy(x => x.WarehouseName)
            .Select(x => new { Label = x.Key, Count = x.Count() })
            .OrderByDescending(x => x.Count)
            .ThenBy(x => x.Label)
            .Take(10)
            .ToList();

        var criticalTop = snapshot
            .Where(x => x.Severity is "Critical" or "Warning" or "Info")
            .OrderBy(x => x.ForecastedDaysUntilStockout)
            .ThenByDescending(x => x.RecommendedReorderQuantity)
            .Take(10)
            .Select(x => new { Label = $"{x.Sku} - {x.ProductName}", Value = x.ForecastedDaysUntilStockout })
            .ToList();

        var recommendedTop = snapshot
            .OrderByDescending(x => x.RecommendedReorderQuantity)
            .ThenBy(x => x.ProductName)
            .Take(10)
            .Select(x => new { Label = $"{x.Sku} - {x.ProductName}", Value = x.RecommendedReorderQuantity })
            .ToList();

        return new
        {
            stockoutBuckets,
            trendBuckets,
            warehouseRisk,
            criticalTop,
            recommendedTop
        };
    }
}
