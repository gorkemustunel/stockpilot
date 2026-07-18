using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using StockPilot.Application.PurchaseOrders.Dtos;
using StockPilot.Application.PurchaseOrders.Services;
using StockPilot.Shared.Constants;

namespace StockPilot.Web.Controllers.Api.V1;

[Route("api/v1/purchase-orders")]
[EnableRateLimiting("api")]
public class PurchaseOrdersApiController : ApiV1ControllerBase
{
    private readonly IPurchaseOrderService _purchaseOrderService;

    public PurchaseOrdersApiController(IPurchaseOrderService purchaseOrderService)
    {
        _purchaseOrderService = purchaseOrderService;
    }

    [HttpGet]
    [Authorize(Roles = $"{RoleConstants.Admin},{RoleConstants.Manager},{RoleConstants.Warehouse}")]
    [ProducesResponseType(typeof(StockPilot.Shared.Models.PagedResult<PurchaseOrderListDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPaged([FromQuery] PurchaseOrderFilterDto filter, CancellationToken cancellationToken)
    {
        _ = cancellationToken;
        return Ok(await _purchaseOrderService.GetPagedAsync(filter));
    }

    [HttpGet("{id:int}")]
    [Authorize(Roles = $"{RoleConstants.Admin},{RoleConstants.Manager},{RoleConstants.Warehouse}")]
    [ProducesResponseType(typeof(PurchaseOrderDetailDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
    {
        _ = cancellationToken;
        var purchaseOrder = await _purchaseOrderService.GetDetailAsync(id);
        return purchaseOrder is null ? NotFoundProblem() : Ok(purchaseOrder);
    }
}
