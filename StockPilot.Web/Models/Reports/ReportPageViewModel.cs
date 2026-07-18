using Microsoft.AspNetCore.Mvc.Rendering;
using StockPilot.Application.Reports.Dtos;

namespace StockPilot.Web.Models.Reports;

public class ReportPageViewModel<T>
{
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string ActionName { get; set; } = string.Empty;
    public string ExportActionName { get; set; } = string.Empty;
    public string CurrencyCode { get; set; } = "TRY";
    public ReportPageDto<T> Report { get; set; } = new();
    public IReadOnlyList<SelectListItem> Warehouses { get; set; } = [];
    public IReadOnlyList<SelectListItem> Products { get; set; } = [];
    public IReadOnlyList<SelectListItem> Categories { get; set; } = [];
    public IReadOnlyList<SelectListItem> Brands { get; set; } = [];
    public IReadOnlyList<SelectListItem> Suppliers { get; set; } = [];
    public IReadOnlyList<SelectListItem> OrderStatuses { get; set; } = [];
    public IReadOnlyList<SelectListItem> ReturnStatuses { get; set; } = [];
    public IReadOnlyList<SelectListItem> MovementTypes { get; set; } = [];
    public bool CanSeeOrderDetails { get; set; }
    public bool CanSeeStockDetails { get; set; }
    public bool CanSeeStockMovementDetails { get; set; }
    public bool CanSeeReturnDetails { get; set; }
}
