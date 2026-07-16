using Microsoft.AspNetCore.Mvc.Rendering;
using StockPilot.Application.Notifications.Dtos;
using StockPilot.Shared.Models;

namespace StockPilot.Web.Models.Notifications;

public class NotificationIndexViewModel
{
    public PagedResult<NotificationListDto> Notifications { get; set; } = new();
    public NotificationFilterDto Filter { get; set; } = new();
    public IReadOnlyList<SelectListItem> StatusOptions { get; set; } = [];
    public IReadOnlyList<SelectListItem> TypeOptions { get; set; } = [];
    public IReadOnlyList<SelectListItem> PriorityOptions { get; set; } = [];
}
