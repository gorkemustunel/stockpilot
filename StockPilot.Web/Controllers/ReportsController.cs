using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using StockPilot.Application.Orders;
using StockPilot.Application.Reports.Dtos;
using StockPilot.Application.Reports.Services;
using StockPilot.Application.Returns;
using StockPilot.Application.Settings.Services;
using StockPilot.Application.StockMovements;
using StockPilot.Domain.Enums;
using StockPilot.Infrastructure.Persistence;
using StockPilot.Shared.Constants;
using StockPilot.Web.Models.Reports;

namespace StockPilot.Web.Controllers;

[Authorize(Policy = "RequireAnyReportAccess")]
public class ReportsController : Controller
{
    private readonly AppDbContext _context;
    private readonly IReportService _reportService;
    private readonly ICompanySettingService _companySettingService;

    public ReportsController(
        IReportService reportService,
        AppDbContext context,
        ICompanySettingService companySettingService)
    {
        _reportService = reportService;
        _context = context;
        _companySettingService = companySettingService;
    }

    public IActionResult Index()
    {
        ViewData["Title"] = "Raporlar";

        var cards = new List<ReportModuleCardViewModel>();
        if (CanAccessSalesReports())
        {
            cards.Add(new ReportModuleCardViewModel
            {
                Title = "Satis Raporu",
                Description = "Siparis adetleri, tutarlar ve musteri bazli satis akislarini izleyin.",
                Icon = "bi bi-cash-coin",
                ActionName = nameof(Sales)
            });
            cards.Add(new ReportModuleCardViewModel
            {
                Title = "Iade Raporu",
                Description = "Iade hacmi, durum dagilimi ve operasyonel iade akislarini takip edin.",
                Icon = "bi bi-arrow-counterclockwise",
                ActionName = nameof(Returns)
            });
            cards.Add(new ReportModuleCardViewModel
            {
                Title = "Urun Performans Raporu",
                Description = "Urun bazinda satis, iade ve brut ciro performansini karsilastirin.",
                Icon = "bi bi-graph-up-arrow",
                ActionName = nameof(ProductPerformance)
            });
        }

        if (CanAccessOperationalReports())
        {
            cards.Add(new ReportModuleCardViewModel
            {
                Title = "Stok Raporu",
                Description = "Depo, urun ve tedarikci bazli mevcut stok durumunu goruntuleyin.",
                Icon = "bi bi-boxes",
                ActionName = nameof(Stock)
            });
            cards.Add(new ReportModuleCardViewModel
            {
                Title = "Kritik Stok Raporu",
                Description = "Kritik esik altinda kalan stok kayitlarini onceliklendirin.",
                Icon = "bi bi-exclamation-triangle",
                ActionName = nameof(CriticalStock)
            });
            cards.Add(new ReportModuleCardViewModel
            {
                Title = "Stok Hareket Raporu",
                Description = "Giris, cikis ve duzeltme hareketlerini zaman bazli inceleyin.",
                Icon = "bi bi-arrow-left-right",
                ActionName = nameof(StockMovements)
            });
        }

        return View(new ReportsIndexViewModel { Cards = cards });
    }

    [Authorize(Policy = "RequireSalesReportAccess")]
    public async Task<IActionResult> Sales([FromQuery] ReportFilterDto filter)
    {
        ViewData["Title"] = "Satis Raporu";
        var report = await _reportService.GetSalesReportAsync(filter);
        var model = await BuildViewModelAsync(
            report,
            "Satis Raporu",
            "Siparis, musteri ve ciro verilerini filtreleyerek takip edin.",
            nameof(Sales),
            nameof(ExportSales));
        return View(model);
    }

    [Authorize(Policy = "RequireOperationalReportAccess")]
    public async Task<IActionResult> Stock([FromQuery] ReportFilterDto filter)
    {
        ViewData["Title"] = "Stok Raporu";
        var report = await _reportService.GetStockReportAsync(filter);
        var model = await BuildViewModelAsync(
            report,
            "Stok Raporu",
            "Mevcut stok seviyelerini depo ve urun bazinda inceleyin.",
            nameof(Stock),
            nameof(ExportStock));
        return View(model);
    }

    [Authorize(Policy = "RequireOperationalReportAccess")]
    public async Task<IActionResult> CriticalStock([FromQuery] ReportFilterDto filter)
    {
        ViewData["Title"] = "Kritik Stok Raporu";
        var report = await _reportService.GetCriticalStockReportAsync(filter);
        var model = await BuildViewModelAsync(
            report,
            "Kritik Stok Raporu",
            "Esik altina dusen urunleri eksik miktar bazinda onceliklendirin.",
            nameof(CriticalStock),
            nameof(ExportCriticalStock));
        return View(model);
    }

    [Authorize(Policy = "RequireOperationalReportAccess")]
    public async Task<IActionResult> StockMovements([FromQuery] ReportFilterDto filter)
    {
        ViewData["Title"] = "Stok Hareket Raporu";
        var report = await _reportService.GetStockMovementReportAsync(filter);
        var model = await BuildViewModelAsync(
            report,
            "Stok Hareket Raporu",
            "Giris, cikis ve duzeltme hareketlerini referans bazinda takip edin.",
            nameof(StockMovements),
            nameof(ExportStockMovements));
        return View(model);
    }

    [Authorize(Policy = "RequireSalesReportAccess")]
    public async Task<IActionResult> Returns([FromQuery] ReportFilterDto filter)
    {
        ViewData["Title"] = "Iade Raporu";
        var report = await _reportService.GetReturnReportAsync(filter);
        var model = await BuildViewModelAsync(
            report,
            "Iade Raporu",
            "Iade durumlari, miktarlar ve siparis kaynaklarini tek ekranda izleyin.",
            nameof(Returns),
            nameof(ExportReturns));
        return View(model);
    }

    [Authorize(Policy = "RequireSalesReportAccess")]
    public async Task<IActionResult> ProductPerformance([FromQuery] ReportFilterDto filter)
    {
        ViewData["Title"] = "Urun Performans Raporu";
        var report = await _reportService.GetProductPerformanceReportAsync(filter);
        var model = await BuildViewModelAsync(
            report,
            "Urun Performans Raporu",
            "Urun bazli satis, iade ve brut ciro performansini degerlendirin.",
            nameof(ProductPerformance),
            nameof(ExportProductPerformance));
        return View(model);
    }

    [Authorize(Policy = "RequireSalesReportAccess")]
    public async Task<IActionResult> ExportSales([FromQuery] ReportFilterDto filter)
    {
        return await ExportAsync(
            () => _reportService.ExportSalesReportAsync(filter),
            $"Satis_Raporu_{DateTime.Now:yyyyMMdd_HHmm}.xlsx",
            nameof(Sales),
            filter);
    }

    [Authorize(Policy = "RequireOperationalReportAccess")]
    public async Task<IActionResult> ExportStock([FromQuery] ReportFilterDto filter)
    {
        return await ExportAsync(
            () => _reportService.ExportStockReportAsync(filter),
            $"Stok_Raporu_{DateTime.Now:yyyyMMdd_HHmm}.xlsx",
            nameof(Stock),
            filter);
    }

    [Authorize(Policy = "RequireOperationalReportAccess")]
    public async Task<IActionResult> ExportCriticalStock([FromQuery] ReportFilterDto filter)
    {
        return await ExportAsync(
            () => _reportService.ExportCriticalStockReportAsync(filter),
            $"Kritik_Stok_Raporu_{DateTime.Now:yyyyMMdd_HHmm}.xlsx",
            nameof(CriticalStock),
            filter);
    }

    [Authorize(Policy = "RequireOperationalReportAccess")]
    public async Task<IActionResult> ExportStockMovements([FromQuery] ReportFilterDto filter)
    {
        return await ExportAsync(
            () => _reportService.ExportStockMovementReportAsync(filter),
            $"Stok_Hareket_Raporu_{DateTime.Now:yyyyMMdd_HHmm}.xlsx",
            nameof(StockMovements),
            filter);
    }

    [Authorize(Policy = "RequireSalesReportAccess")]
    public async Task<IActionResult> ExportReturns([FromQuery] ReportFilterDto filter)
    {
        return await ExportAsync(
            () => _reportService.ExportReturnReportAsync(filter),
            $"Iade_Raporu_{DateTime.Now:yyyyMMdd_HHmm}.xlsx",
            nameof(Returns),
            filter);
    }

    [Authorize(Policy = "RequireSalesReportAccess")]
    public async Task<IActionResult> ExportProductPerformance([FromQuery] ReportFilterDto filter)
    {
        return await ExportAsync(
            () => _reportService.ExportProductPerformanceReportAsync(filter),
            $"Urun_Performans_Raporu_{DateTime.Now:yyyyMMdd_HHmm}.xlsx",
            nameof(ProductPerformance),
            filter);
    }

    private async Task<FileContentResult> ExportSuccessAsync(Task<byte[]> exportTask, string fileName)
    {
        var content = await exportTask;
        return File(content, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
    }

    private async Task<IActionResult> ExportAsync(
        Func<Task<byte[]>> exportAction,
        string fileName,
        string fallbackAction,
        ReportFilterDto filter)
    {
        try
        {
            return await ExportSuccessAsync(exportAction(), fileName);
        }
        catch (InvalidOperationException ex)
        {
            TempData["ErrorMessage"] = ex.Message;
            return RedirectToAction(fallbackAction, BuildRouteValues(filter));
        }
    }

    private async Task<ReportPageViewModel<T>> BuildViewModelAsync<T>(
        ReportPageDto<T> report,
        string title,
        string description,
        string actionName,
        string exportActionName)
    {
        var settings = await _companySettingService.GetAsync();
        return new ReportPageViewModel<T>
        {
            Title = title,
            Description = description,
            ActionName = actionName,
            ExportActionName = exportActionName,
            CurrencyCode = settings.CurrencyCode,
            Report = report,
            Warehouses = await BuildWarehouseOptionsAsync(),
            Products = await BuildProductOptionsAsync(),
            Categories = await BuildCategoryOptionsAsync(),
            Brands = await BuildBrandOptionsAsync(),
            Suppliers = await BuildSupplierOptionsAsync(),
            OrderStatuses = BuildOrderStatusOptions(),
            ReturnStatuses = BuildReturnStatusOptions(),
            MovementTypes = BuildMovementTypeOptions(),
            CanSeeOrderDetails = User.IsInRole(RoleConstants.Admin) || User.IsInRole(RoleConstants.Manager) || User.IsInRole(RoleConstants.Sales),
            CanSeeStockDetails = User.IsInRole(RoleConstants.Admin) || User.IsInRole(RoleConstants.Manager) || User.IsInRole(RoleConstants.Warehouse),
            CanSeeStockMovementDetails = User.IsInRole(RoleConstants.Admin) || User.IsInRole(RoleConstants.Manager) || User.IsInRole(RoleConstants.Warehouse),
            CanSeeReturnDetails = User.IsInRole(RoleConstants.Admin) || User.IsInRole(RoleConstants.Manager) || User.IsInRole(RoleConstants.Sales)
        };
    }

    private async Task<IReadOnlyList<SelectListItem>> BuildWarehouseOptionsAsync()
    {
        return await _context.Warehouses
            .AsNoTracking()
            .OrderBy(x => x.Name)
            .Select(x => new SelectListItem(x.Name, x.Id.ToString()))
            .ToListAsync();
    }

    private async Task<IReadOnlyList<SelectListItem>> BuildProductOptionsAsync()
    {
        return await _context.Products
            .AsNoTracking()
            .OrderBy(x => x.Name)
            .Select(x => new SelectListItem($"{x.SKU} - {x.Name}", x.Id.ToString()))
            .ToListAsync();
    }

    private async Task<IReadOnlyList<SelectListItem>> BuildCategoryOptionsAsync()
    {
        return await _context.Categories
            .AsNoTracking()
            .OrderBy(x => x.Name)
            .Select(x => new SelectListItem(x.Name, x.Id.ToString()))
            .ToListAsync();
    }

    private async Task<IReadOnlyList<SelectListItem>> BuildBrandOptionsAsync()
    {
        return await _context.Brands
            .AsNoTracking()
            .OrderBy(x => x.Name)
            .Select(x => new SelectListItem(x.Name, x.Id.ToString()))
            .ToListAsync();
    }

    private async Task<IReadOnlyList<SelectListItem>> BuildSupplierOptionsAsync()
    {
        return await _context.Suppliers
            .AsNoTracking()
            .OrderBy(x => x.CompanyName)
            .Select(x => new SelectListItem(x.CompanyName, x.Id.ToString()))
            .ToListAsync();
    }

    private static IReadOnlyList<SelectListItem> BuildOrderStatusOptions()
    {
        return OrderStatusWorkflow.GetFilterStatuses()
            .Select(x => new SelectListItem(x.Value, x.Key))
            .ToList();
    }

    private static IReadOnlyList<SelectListItem> BuildReturnStatusOptions()
    {
        return ReturnStatusWorkflow.GetFilterStatuses()
            .Select(x => new SelectListItem(x.Value, x.Key))
            .ToList();
    }

    private static IReadOnlyList<SelectListItem> BuildMovementTypeOptions()
    {
        return Enum.GetValues<StockMovementType>()
            .Select(x => new SelectListItem(StockMovementTypeDisplayHelper.GetDisplayName(x), x.ToString()))
            .ToList();
    }

    private bool CanAccessOperationalReports()
    {
        return User.IsInRole(RoleConstants.Admin) ||
               User.IsInRole(RoleConstants.Manager) ||
               User.IsInRole(RoleConstants.Warehouse) ||
               User.IsInRole(RoleConstants.Accounting);
    }

    private bool CanAccessSalesReports()
    {
        return User.IsInRole(RoleConstants.Admin) ||
               User.IsInRole(RoleConstants.Manager) ||
               User.IsInRole(RoleConstants.Sales) ||
               User.IsInRole(RoleConstants.Accounting);
    }

    private static object BuildRouteValues(ReportFilterDto filter)
    {
        return new
        {
            filter.SearchTerm,
            filter.DateFrom,
            filter.DateTo,
            filter.WarehouseId,
            filter.ProductId,
            filter.CategoryId,
            filter.BrandId,
            filter.SupplierId,
            OrderStatus = filter.OrderStatus?.ToString(),
            ReturnStatus = filter.ReturnStatus?.ToString(),
            StockMovementType = filter.StockMovementType?.ToString(),
            filter.IsCritical,
            filter.Page,
            filter.PageSize
        };
    }
}
