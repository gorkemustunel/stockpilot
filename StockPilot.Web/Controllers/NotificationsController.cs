using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using StockPilot.Application.Notifications.Dtos;
using StockPilot.Application.Notifications.Services;
using StockPilot.Domain.Enums;
using StockPilot.Shared.Constants;
using StockPilot.Infrastructure.Helpers;
using StockPilot.Web.Models.Notifications;

namespace StockPilot.Web.Controllers;

[Authorize]
[Route("[controller]")]
public class NotificationsController : Controller
{
    private readonly INotificationService _notificationService;

    public NotificationsController(INotificationService notificationService)
    {
        _notificationService = notificationService;
    }

    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] NotificationFilterDto filter, CancellationToken cancellationToken = default)
    {
        ViewData["Title"] = "Bildirimler";

        var userContext = GetCurrentUserContext();
        var notifications = await _notificationService.GetPagedAsync(filter, userContext.UserId, userContext.RoleName, cancellationToken);
        var model = new NotificationIndexViewModel
        {
            Notifications = notifications,
            Filter = filter,
            StatusOptions = BuildStatusOptions(),
            TypeOptions = BuildTypeOptions(),
            PriorityOptions = BuildPriorityOptions()
        };

        return View(model);
    }

    [HttpGet("Detail/{id:int}")]
    public async Task<IActionResult> Detail(int id, CancellationToken cancellationToken = default)
    {
        var userContext = GetCurrentUserContext();
        await _notificationService.MarkAsReadAsync(id, userContext.UserId, userContext.RoleName, cancellationToken);
        var notification = await _notificationService.GetDetailAsync(id, userContext.UserId, userContext.RoleName, cancellationToken);

        if (notification is null)
        {
            return NotFound();
        }

        ViewData["Title"] = "Bildirim Detayi";
        return View(notification);
    }

    [HttpGet("Widget")]
    public async Task<IActionResult> Widget(CancellationToken cancellationToken = default)
    {
        var userContext = GetCurrentUserContext();
        var widget = await _notificationService.GetWidgetAsync(userContext.UserId, userContext.RoleName, 10, cancellationToken);
        return Json(widget);
    }

    [HttpPost("MarkAllAsRead")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllAsRead(string? returnUrl = null, CancellationToken cancellationToken = default)
    {
        var userContext = GetCurrentUserContext();
        var result = await _notificationService.MarkAllAsReadAsync(userContext.UserId, userContext.RoleName, cancellationToken);
        if (result.Succeeded)
        {
            TempData["SuccessMessage"] = result.Message;
        }
        else
        {
            TempData["ErrorMessage"] = result.Errors.FirstOrDefault() ?? result.Message;
        }

        return SafeRedirect(returnUrl);
    }

    [HttpPost("Archive")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Archive(int id, string? returnUrl = null, CancellationToken cancellationToken = default)
    {
        var userContext = GetCurrentUserContext();
        var result = await _notificationService.ArchiveAsync(id, userContext.UserId, userContext.RoleName, cancellationToken);
        if (result.Succeeded)
        {
            TempData["SuccessMessage"] = result.Message;
        }
        else
        {
            TempData["ErrorMessage"] = result.Errors.FirstOrDefault() ?? result.Message;
        }

        return SafeRedirect(returnUrl, nameof(Index));
    }

    [HttpGet("ExportExcel")]
    public async Task<IActionResult> ExportExcel([FromQuery] NotificationFilterDto filter, CancellationToken cancellationToken = default)
    {
        var userContext = GetCurrentUserContext();
        var bytes = await _notificationService.ExportExcelAsync(filter, userContext.UserId, userContext.RoleName, cancellationToken);
        var fileName = $"Bildirimler_{DateTime.Now:yyyyMMdd_HHmm}.xlsx";
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
    }

    [HttpGet("ExportCsv")]
    public async Task<IActionResult> ExportCsv([FromQuery] NotificationFilterDto filter, CancellationToken cancellationToken = default)
    {
        var userContext = GetCurrentUserContext();
        var bytes = await _notificationService.ExportCsvAsync(filter, userContext.UserId, userContext.RoleName, cancellationToken);
        var fileName = $"Bildirimler_{DateTime.Now:yyyyMMdd_HHmm}.csv";
        return File(bytes, "text/csv; charset=utf-8", fileName);
    }

    private IActionResult SafeRedirect(string? returnUrl, string fallbackAction = nameof(Index))
    {
        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return Redirect(returnUrl);
        }

        return RedirectToAction(fallbackAction);
    }

    private (int UserId, string RoleName) GetCurrentUserContext()
    {
        var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
        _ = int.TryParse(userIdValue, out var userId);

        var roleName = User.IsInRole(RoleConstants.Admin)
            ? RoleConstants.Admin
            : User.IsInRole(RoleConstants.Manager)
                ? RoleConstants.Manager
                : User.IsInRole(RoleConstants.Warehouse)
                    ? RoleConstants.Warehouse
                    : User.IsInRole(RoleConstants.Sales)
                        ? RoleConstants.Sales
                        : User.IsInRole(RoleConstants.Accounting)
                            ? RoleConstants.Accounting
                            : string.Empty;

        return (userId, roleName);
    }

    private static IReadOnlyList<SelectListItem> BuildStatusOptions()
    {
        return new List<SelectListItem>
        {
            new("Hepsi", string.Empty),
            new(NotificationDisplayHelper.GetStatusDisplayName(NotificationStatus.Unread), NotificationStatus.Unread.ToString()),
            new(NotificationDisplayHelper.GetStatusDisplayName(NotificationStatus.Read), NotificationStatus.Read.ToString()),
            new(NotificationDisplayHelper.GetStatusDisplayName(NotificationStatus.Archived), NotificationStatus.Archived.ToString()),
            new(NotificationDisplayHelper.GetStatusDisplayName(NotificationStatus.Expired), NotificationStatus.Expired.ToString())
        };
    }

    private static IReadOnlyList<SelectListItem> BuildTypeOptions()
    {
        var items = Enum.GetValues<NotificationType>()
            .Select(x => new SelectListItem(NotificationDisplayHelper.GetTypeDisplayName(x), x.ToString()))
            .ToList();
        items.Insert(0, new SelectListItem("Hepsi", string.Empty));
        return items;
    }

    private static IReadOnlyList<SelectListItem> BuildPriorityOptions()
    {
        var items = Enum.GetValues<NotificationPriority>()
            .Select(x => new SelectListItem(NotificationDisplayHelper.GetPriorityDisplayName(x), x.ToString()))
            .ToList();
        items.Insert(0, new SelectListItem("Hepsi", string.Empty));
        return items;
    }
}
