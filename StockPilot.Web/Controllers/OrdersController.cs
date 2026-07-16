using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using StockPilot.Application.Orders;
using StockPilot.Application.Orders.Dtos;
using StockPilot.Application.Orders.Services;
using StockPilot.Infrastructure.Persistence;
using StockPilot.Web.Models.Orders;

namespace StockPilot.Web.Controllers;

[Authorize(Policy = "RequireSalesAccess")]
public class OrdersController : Controller
{
    private readonly IOrderService _orderService;
    private readonly AppDbContext _context;

    public OrdersController(IOrderService orderService, AppDbContext context)
    {
        _orderService = orderService;
        _context = context;
    }

    public async Task<IActionResult> Index([FromQuery] OrderFilterDto filter)
    {
        ViewData["Title"] = "Siparisler";

        var model = new OrderIndexViewModel
        {
            Filter = filter,
            Orders = await _orderService.GetPagedAsync(filter),
            Statuses = GetStatusOptions()
        };

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        ViewData["Title"] = "Yeni Siparis";
        var model = new OrderCreateViewModel();
        await PopulateLookupDataAsync(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(OrderCreateViewModel model)
    {
        ViewData["Title"] = "Yeni Siparis";

        model.Order.OrderItems ??= [];
        model.Order.OrderItems = model.Order.OrderItems
            .Where(x => x.ProductId > 0 || x.Quantity > 0 || x.UnitPrice > 0)
            .ToList();

        if (model.Order.OrderItems.Count == 0)
        {
            ModelState.AddModelError(string.Empty, "Sipariste en az 1 urun olmalidir.");
        }

        if (!ModelState.IsValid)
        {
            if (model.Order.OrderItems.Count == 0)
            {
                model.Order.OrderItems.Add(new CreateOrderItemDto());
            }

            await PopulateLookupDataAsync(model);
            return View(model);
        }

        var result = await _orderService.CreateAsync(model.Order);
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

            if (model.Order.OrderItems.Count == 0)
            {
                model.Order.OrderItems.Add(new CreateOrderItemDto());
            }

            await PopulateLookupDataAsync(model);
            return View(model);
        }

        TempData["SuccessMessage"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var order = await _orderService.GetForUpdateAsync(id);
        if (order is null)
        {
            var existingOrder = await _orderService.GetDetailAsync(id);
            if (existingOrder is null)
            {
                return NotFound();
            }

            TempData["InfoMessage"] = "Sadece taslak siparisler duzenlenebilir.";
            return RedirectToAction(nameof(Detail), new { id });
        }

        ViewData["Title"] = "Siparis Duzenle";
        var model = new OrderEditViewModel
        {
            Order = order,
            Products = await GetProductOptionsAsync()
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(OrderEditViewModel model)
    {
        ViewData["Title"] = "Siparis Duzenle";

        model.Order.Items ??= [];
        model.Order.Items = model.Order.Items
            .Where(x => x.ProductId > 0 || x.Quantity > 0 || x.UnitPrice > 0 || x.Id.HasValue)
            .ToList();

        if (model.Order.Items.Count == 0)
        {
            ModelState.AddModelError(string.Empty, "Sipariste en az 1 urun olmalidir.");
        }

        if (!ModelState.IsValid)
        {
            if (model.Order.Items.Count == 0)
            {
                model.Order.Items.Add(new UpdateOrderItemDto());
            }

            model.Products = await GetProductOptionsAsync();
            return View(model);
        }

        var result = await _orderService.UpdateAsync(model.Order);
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

            if (model.Order.Items.Count == 0)
            {
                model.Order.Items.Add(new UpdateOrderItemDto());
            }

            model.Products = await GetProductOptionsAsync();
            return View(model);
        }

        TempData["SuccessMessage"] = result.Message;
        return RedirectToAction(nameof(Detail), new { id = model.Order.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Detail(int id)
    {
        ViewData["Title"] = "Siparis Detay";

        var order = await _orderService.GetDetailAsync(id);
        if (order is null)
        {
            return NotFound();
        }

        var model = new OrderDetailViewModel
        {
            Order = order,
            AllowedStatusTransitions = await _orderService.GetAllowedStatusTransitionsAsync(id),
            CanEdit = OrderStatusWorkflow.CanEdit(OrderStatusWorkflow.ParseCode(order.Status) ?? Domain.Enums.OrderStatus.New)
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeStatus(ChangeOrderStatusDto model)
    {
        var result = await _orderService.ChangeStatusAsync(model);
        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Message;
        return RedirectToAction(nameof(Detail), new { id = model.OrderId });
    }

    private async Task PopulateLookupDataAsync(OrderCreateViewModel model)
    {
        model.Products = await GetProductOptionsAsync();
    }

    private async Task<IReadOnlyList<SelectListItem>> GetProductOptionsAsync()
    {
        return await _context.Products
            .AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.Name)
            .Select(x => new SelectListItem
            {
                Value = x.Id.ToString(),
                Text = $"{x.SKU} - {x.Name}"
            })
            .ToListAsync();
    }

    private static IReadOnlyList<SelectListItem> GetStatusOptions()
    {
        return OrderStatusWorkflow.GetFilterStatuses()
            .Select(x => new SelectListItem
            {
                Value = x.Key,
                Text = x.Value
            })
            .ToList();
    }
}
