using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using StockPilot.Application.Orders;
using StockPilot.Application.Returns;
using StockPilot.Application.Returns.Dtos;
using StockPilot.Application.Returns.Services;
using StockPilot.Domain.Enums;
using StockPilot.Infrastructure.Persistence;
using StockPilot.Shared.Constants;
using StockPilot.Shared.Models;
using StockPilot.Web.Models.Returns;

namespace StockPilot.Web.Controllers;

[Authorize(Policy = "RequireReturnAccess")]
public class ReturnsController : Controller
{
    private readonly IOrderReturnService _orderReturnService;
    private readonly AppDbContext _context;

    public ReturnsController(IOrderReturnService orderReturnService, AppDbContext context)
    {
        _orderReturnService = orderReturnService;
        _context = context;
    }

    public async Task<IActionResult> Index([FromQuery] ReturnFilterDto filter)
    {
        ViewData["Title"] = "Iadeler";

        var model = new ReturnIndexViewModel
        {
            Filter = filter,
            Returns = await _orderReturnService.GetPagedAsync(filter),
            Statuses = ReturnStatusWorkflow.GetFilterStatuses()
                .Select(x => new SelectListItem
                {
                    Value = x.Key,
                    Text = x.Value
                })
                .ToList()
        };

        return View(model);
    }

    [HttpGet]
    [Authorize(Policy = "RequireReturnReviewAccess")]
    public async Task<IActionResult> Create()
    {
        ViewData["Title"] = "Yeni Iade";
        var model = await BuildCreateViewModelAsync();
        return View(model);
    }

    [HttpPost]
    [Authorize(Policy = "RequireReturnReviewAccess")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ReturnCreateViewModel model)
    {
        ViewData["Title"] = "Yeni Iade";

        model.Return.Items ??= [];
        model.Return.Items = model.Return.Items
            .Where(x => x.OrderItemId > 0)
            .ToList();

        if (model.Return.Items.All(x => x.Quantity <= 0))
        {
            ModelState.AddModelError(string.Empty, "Iadede en az 1 urun secilmelidir.");
        }

        if (!ModelState.IsValid)
        {
            await PopulateLookupDataAsync(model);
            return View(model);
        }

        var result = await _orderReturnService.CreateAsync(model.Return);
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

            await PopulateLookupDataAsync(model);
            return View(model);
        }

        TempData["SuccessMessage"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Detail(int id)
    {
        ViewData["Title"] = "Iade Detay";

        var model = await BuildDetailViewModelAsync(id);
        if (model is null)
        {
            return NotFound();
        }

        return View(model);
    }

    [HttpPost]
    [Authorize(Policy = "RequireReturnReviewAccess")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateConditions(int returnHeaderId, byte[] rowVersion, List<UpdateReturnItemConditionDto> items)
    {
        var result = await _orderReturnService.UpdateItemConditionsAsync(returnHeaderId, rowVersion, items);
        SetTempDataMessage(result);
        return RedirectToAction(nameof(Detail), new { id = returnHeaderId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeStatus(ChangeReturnStatusDto dto)
    {
        if (!CanChangeReturnStatus(dto.NewStatus))
        {
            return Forbid();
        }

        var result = await _orderReturnService.ChangeStatusAsync(dto);
        SetTempDataMessage(result);
        return RedirectToAction(nameof(Detail), new { id = dto.ReturnHeaderId });
    }

    private async Task<ReturnCreateViewModel> BuildCreateViewModelAsync()
    {
        var model = new ReturnCreateViewModel();
        await PopulateLookupDataAsync(model);
        return model;
    }

    private async Task<ReturnDetailViewModel?> BuildDetailViewModelAsync(int id)
    {
        var detail = await _orderReturnService.GetDetailAsync(id);
        if (detail is null)
        {
            return null;
        }

        var transitions = await _orderReturnService.GetAllowedStatusTransitionsAsync(id);
        return new ReturnDetailViewModel
        {
            Return = detail,
            AllowedStatusTransitions = transitions,
            ConditionOptions = BuildConditionOptions(),
            CanUpdateConditions = CanReviewReturns() &&
                                  detail.StatusCode is ReturnStatus.Pending or ReturnStatus.Approved,
            CanReview = CanReviewReturns(),
            CanWarehouseAction = CanHandleWarehouseReturnActions()
        };
    }

    private async Task PopulateLookupDataAsync(ReturnCreateViewModel model)
    {
        var productMap = await _context.Products
            .IgnoreQueryFilters()
            .AsNoTracking()
            .ToDictionaryAsync(x => x.Id);

        var deliveredOrders = await _context.Orders
            .AsNoTracking()
            .Include(x => x.Customer)
            .Include(x => x.OrderItems)
            .Where(x => x.Status == OrderStatus.Delivered)
            .OrderByDescending(x => x.CreatedDate)
            .ToListAsync();

        model.DeliveredOrders = deliveredOrders
            .Select(x => new SelectListItem
            {
                Value = x.Id.ToString(),
                Text = $"{x.OrderNumber} - {x.Customer.FullName}"
            })
            .ToList();

        model.OrderCatalog = deliveredOrders
            .Select(order => new ReturnOrderLookupViewModel
            {
                OrderId = order.Id,
                OrderNo = order.OrderNumber,
                CustomerName = order.Customer.FullName,
                Items = order.OrderItems
                    .OrderBy(x => x.Id)
                    .Select(item =>
                    {
                        productMap.TryGetValue(item.ProductId, out var product);
                        return new ReturnOrderItemLookupViewModel
                        {
                            OrderItemId = item.Id,
                            ProductId = item.ProductId,
                            SKU = product?.SKU ?? "-",
                            ProductName = product?.Name ?? "Silinmis urun",
                            OrderedQuantity = item.Quantity,
                            ProductDeleted = product?.IsDeleted ?? true
                        };
                    })
                    .ToList()
            })
            .ToList();
    }

    private IReadOnlyList<SelectListItem> BuildConditionOptions()
    {
        return
        [
            new SelectListItem { Value = ProductCondition.New.ToString(), Text = "Yeni" },
            new SelectListItem { Value = ProductCondition.OpenBox.ToString(), Text = "Acik Kutu" },
            new SelectListItem { Value = ProductCondition.Damaged.ToString(), Text = "Hasarli" },
            new SelectListItem { Value = ProductCondition.MissingPart.ToString(), Text = "Eksik Parca" },
            new SelectListItem { Value = ProductCondition.Unusable.ToString(), Text = "Kullanilamaz" }
        ];
    }

    private bool CanReviewReturns()
    {
        return User.IsInRole(RoleConstants.Admin) ||
               User.IsInRole(RoleConstants.Manager) ||
               User.IsInRole(RoleConstants.Sales);
    }

    private bool CanHandleWarehouseReturnActions()
    {
        return User.IsInRole(RoleConstants.Admin) ||
               User.IsInRole(RoleConstants.Manager) ||
               User.IsInRole(RoleConstants.Warehouse);
    }

    private bool CanChangeReturnStatus(ReturnStatus status)
    {
        var normalizedStatus = ReturnStatusWorkflow.Normalize(status);
        return normalizedStatus switch
        {
            ReturnStatus.Approved or ReturnStatus.Rejected => CanReviewReturns(),
            ReturnStatus.AddedToStock or ReturnStatus.Scrapped => CanHandleWarehouseReturnActions(),
            _ => false
        };
    }

    private void SetTempDataMessage(OperationResult result)
    {
        if (result.Succeeded)
        {
            TempData["SuccessMessage"] = result.Message;
            return;
        }

        TempData["ErrorMessage"] = result.Errors.Count > 0
            ? string.Join(" ", result.Errors)
            : result.Message;
    }
}
