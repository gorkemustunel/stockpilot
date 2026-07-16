using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StockPilot.Application.Imports.Dtos;
using StockPilot.Application.Imports.Enums;
using StockPilot.Application.Imports.Services;
using StockPilot.Shared.Constants;
using StockPilot.Web.Models.Imports;

namespace StockPilot.Web.Controllers;

[Authorize(Roles = $"{RoleConstants.Admin},{RoleConstants.Manager},{RoleConstants.Warehouse}")]
public class ImportController : Controller
{
    private readonly IExcelImportService _excelImportService;

    public ImportController(IExcelImportService excelImportService)
    {
        _excelImportService = excelImportService;
    }

    [HttpGet]
    public IActionResult Index()
    {
        ViewData["Title"] = "Excel Ice Aktarma";
        var canManageMasterData = User.IsInRole(RoleConstants.Admin) || User.IsInRole(RoleConstants.Manager);
        var canManageStocks = canManageMasterData || User.IsInRole(RoleConstants.Warehouse);

        return View(new ImportIndexViewModel
        {
            CanAccessProductImport = canManageMasterData,
            CanAccessSupplierImport = canManageMasterData,
            CanAccessStockImport = canManageStocks,
            CanAccessProductExport = canManageMasterData,
            CanAccessStockExport = canManageStocks
        });
    }

    [HttpGet]
    [Authorize(Policy = "RequireProductImportAccess")]
    public IActionResult Product()
    {
        ViewData["Title"] = "Urun Excel Ice Aktarma";
        return View(new ImportUploadViewModel
        {
            Options = new ExcelImportOptionsDto
            {
                StopOnFirstError = true
            }
        });
    }

    [HttpPost]
    [Authorize(Policy = "RequireProductImportAccess")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> PreviewProduct(ImportUploadViewModel model, CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Urun Excel On Izleme";

        if (model.File is null)
        {
            ModelState.AddModelError(nameof(model.File), "Excel dosyasi secimi zorunludur.");
        }

        if (!ModelState.IsValid)
        {
            return View("Product", model);
        }

        try
        {
            await using var stream = model.File!.OpenReadStream();
            var preview = await _excelImportService.PreviewProductImportAsync(stream, model.File.FileName, model.Options, cancellationToken);
            return View("ProductPreview", new ImportPreviewViewModel
            {
                Preview = preview,
                Options = model.Options
            });
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View("Product", model);
        }
    }

    [HttpPost]
    [Authorize(Policy = "RequireProductImportAccess")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ExecuteProduct(string importToken, ExcelImportOptionsDto options, CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Urun Excel Sonucu";

        try
        {
            var result = await _excelImportService.ExecuteProductImportAsync(importToken, options, cancellationToken);
            ViewBag.ImportToken = importToken;
            ViewBag.ImportType = ImportType.Products;
            return View("ProductResult", new ImportExecutionResultViewModel { Result = result });
        }
        catch (InvalidOperationException ex)
        {
            TempData["ErrorMessage"] = ex.Message;
            return RedirectToAction(nameof(Product));
        }
    }

    [HttpGet]
    [Authorize(Policy = "RequireSupplierImportAccess")]
    public IActionResult Supplier()
    {
        ViewData["Title"] = "Tedarikci Excel Ice Aktarma";
        return View(new ImportUploadViewModel
        {
            Options = new ExcelImportOptionsDto
            {
                StopOnFirstError = true
            }
        });
    }

    [HttpPost]
    [Authorize(Policy = "RequireSupplierImportAccess")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> PreviewSupplier(ImportUploadViewModel model, CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Tedarikci Excel On Izleme";

        if (model.File is null)
        {
            ModelState.AddModelError(nameof(model.File), "Excel dosyasi secimi zorunludur.");
        }

        if (!ModelState.IsValid)
        {
            return View("Supplier", model);
        }

        try
        {
            await using var stream = model.File!.OpenReadStream();
            var preview = await _excelImportService.PreviewSupplierImportAsync(stream, model.File.FileName, model.Options, cancellationToken);
            return View("SupplierPreview", new ImportPreviewViewModel
            {
                Preview = preview,
                Options = model.Options
            });
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View("Supplier", model);
        }
    }

    [HttpPost]
    [Authorize(Policy = "RequireSupplierImportAccess")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ExecuteSupplier(string importToken, ExcelImportOptionsDto options, CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Tedarikci Excel Sonucu";

        try
        {
            var result = await _excelImportService.ExecuteSupplierImportAsync(importToken, options, cancellationToken);
            ViewBag.ImportToken = importToken;
            ViewBag.ImportType = ImportType.Suppliers;
            return View("SupplierResult", new ImportExecutionResultViewModel { Result = result });
        }
        catch (InvalidOperationException ex)
        {
            TempData["ErrorMessage"] = ex.Message;
            return RedirectToAction(nameof(Supplier));
        }
    }

    [HttpGet]
    [Authorize(Policy = "RequireStockImportAccess")]
    public IActionResult InitialStock()
    {
        ViewData["Title"] = "Stok Excel Ice Aktarma";
        return View(new ImportUploadViewModel
        {
            Options = new ExcelImportOptionsDto
            {
                StopOnFirstError = true
            }
        });
    }

    [HttpPost]
    [Authorize(Policy = "RequireStockImportAccess")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> PreviewInitialStock(ImportUploadViewModel model, CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Stok Excel On Izleme";

        if (model.File is null)
        {
            ModelState.AddModelError(nameof(model.File), "Excel dosyasi secimi zorunludur.");
        }

        if (!ModelState.IsValid)
        {
            return View("InitialStock", model);
        }

        try
        {
            await using var stream = model.File!.OpenReadStream();
            var preview = await _excelImportService.PreviewInitialStockImportAsync(stream, model.File.FileName, model.Options, cancellationToken);
            return View("InitialStockPreview", new ImportPreviewViewModel
            {
                Preview = preview,
                Options = model.Options
            });
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View("InitialStock", model);
        }
    }

    [HttpPost]
    [Authorize(Policy = "RequireStockImportAccess")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ExecuteInitialStock(string importToken, ExcelImportOptionsDto options, CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Stok Excel Sonucu";

        try
        {
            var result = await _excelImportService.ExecuteInitialStockImportAsync(importToken, options, cancellationToken);
            ViewBag.ImportToken = importToken;
            ViewBag.ImportType = ImportType.InitialStocks;
            return View("InitialStockResult", new ImportExecutionResultViewModel { Result = result });
        }
        catch (InvalidOperationException ex)
        {
            TempData["ErrorMessage"] = ex.Message;
            return RedirectToAction(nameof(InitialStock));
        }
    }

    [HttpGet]
    [Authorize(Policy = "RequireProductImportAccess")]
    public async Task<FileResult> DownloadProductTemplate()
    {
        var bytes = await _excelImportService.GenerateProductTemplateAsync();
        return File(bytes,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            "StockPilot_Product_Import_Template.xlsx");
    }

    [HttpGet]
    [Authorize(Policy = "RequireSupplierImportAccess")]
    public async Task<FileResult> DownloadSupplierTemplate()
    {
        var bytes = await _excelImportService.GenerateSupplierTemplateAsync();
        return File(bytes,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            "StockPilot_Supplier_Import_Template.xlsx");
    }

    [HttpGet]
    [Authorize(Policy = "RequireStockImportAccess")]
    public async Task<FileResult> DownloadInitialStockTemplate()
    {
        var bytes = await _excelImportService.GenerateInitialStockTemplateAsync();
        return File(bytes,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            "StockPilot_Initial_Stock_Import_Template.xlsx");
    }

    [HttpGet]
    [Authorize(Policy = "RequireProductExportAccess")]
    public async Task<FileResult> ExportProductsForImport(CancellationToken cancellationToken)
    {
        var bytes = await _excelImportService.ExportProductsForImportAsync(cancellationToken);
        return File(bytes,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"Urunler_Import_Formatinda_{DateTime.UtcNow:yyyyMMdd_HHmm}.xlsx");
    }

    [HttpGet]
    [Authorize(Policy = "RequireStockExportAccess")]
    public async Task<FileResult> ExportCurrentStocksForImport(CancellationToken cancellationToken)
    {
        var bytes = await _excelImportService.ExportCurrentStocksForImportAsync(cancellationToken);
        return File(bytes,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"Mevcut_Stoklar_Import_Formatinda_{DateTime.UtcNow:yyyyMMdd_HHmm}.xlsx");
    }

    [HttpGet]
    public async Task<IActionResult> DownloadErrorReport(string importToken, ImportType importType, CancellationToken cancellationToken)
    {
        try
        {
            var result = await _excelImportService.GetExecutionResultAsync(importToken, importType, cancellationToken);

            if (result?.ErrorReportBytes is null || string.IsNullOrWhiteSpace(result.ErrorReportFileName))
            {
                TempData["ErrorMessage"] = "Indirilebilir hata raporu bulunamadi.";
                return RedirectToAction(GetImportActionName(importType));
            }

            return File(result.ErrorReportBytes,
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                result.ErrorReportFileName);
        }
        catch (InvalidOperationException ex)
        {
            TempData["ErrorMessage"] = ex.Message;
            return RedirectToAction(GetImportActionName(importType));
        }
    }

    private static string GetImportActionName(ImportType importType)
    {
        return importType switch
        {
            ImportType.Products => nameof(Product),
            ImportType.Suppliers => nameof(Supplier),
            _ => nameof(InitialStock)
        };
    }
}
