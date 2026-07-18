using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using StockPilot.Application.Orders.Dtos;
using StockPilot.Application.Orders.Services;
using StockPilot.Shared.Constants;

namespace StockPilot.Web.Controllers.Api.V1;

[Route("api/v1/orders")]
[EnableRateLimiting("api")]
public class OrdersApiController : ApiV1ControllerBase
{
    private readonly IOrderService _orderService;

    public OrdersApiController(IOrderService orderService)
    {
        _orderService = orderService;
    }

    [HttpGet]
    [Authorize(Roles = $"{RoleConstants.Admin},{RoleConstants.Manager},{RoleConstants.Sales}")]
    [ProducesResponseType(typeof(StockPilot.Shared.Models.PagedResult<OrderListDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPaged([FromQuery] OrderFilterDto filter, CancellationToken cancellationToken)
    {
        _ = cancellationToken;
        return Ok(await _orderService.GetPagedAsync(filter));
    }

    [HttpGet("{id:int}")]
    [Authorize(Roles = $"{RoleConstants.Admin},{RoleConstants.Manager},{RoleConstants.Sales}")]
    [ProducesResponseType(typeof(OrderDetailDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
    {
        _ = cancellationToken;
        var order = await _orderService.GetDetailAsync(id);
        return order is null ? NotFoundProblem() : Ok(order);
    }

    [HttpPost]
    [Authorize(Roles = $"{RoleConstants.Admin},{RoleConstants.Manager},{RoleConstants.Sales}")]
    [ProducesResponseType(typeof(OrderDetailDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] CreateOrderDto dto, CancellationToken cancellationToken)
    {
        _ = cancellationToken;
        var result = await _orderService.CreateAsync(dto);
        if (!result.Succeeded)
        {
            return MapOperationResult(result);
        }

        var orderNo = ExtractOrderNumber(result.Message);
        if (string.IsNullOrWhiteSpace(orderNo))
        {
            return Ok(new { message = result.Message });
        }

        var created = await _orderService.GetPagedAsync(new OrderFilterDto
        {
            SearchTerm = orderNo,
            Page = 1,
            PageSize = 1
        });

        var createdOrder = created.Items.FirstOrDefault(x => x.OrderNo == orderNo);
        if (createdOrder is null)
        {
            return Ok(new { message = result.Message });
        }

        var detail = await _orderService.GetDetailAsync(createdOrder.Id);
        return detail is null
            ? CreatedAtAction(nameof(GetById), new { id = createdOrder.Id }, createdOrder)
            : CreatedAtAction(nameof(GetById), new { id = createdOrder.Id }, detail);
    }

    private static string? ExtractOrderNumber(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return null;
        }

        var marker = "Siparis ";
        var endMarker = " basariyla";
        var startIndex = message.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        var endIndex = message.IndexOf(endMarker, StringComparison.OrdinalIgnoreCase);
        if (startIndex < 0 || endIndex <= startIndex + marker.Length)
        {
            return null;
        }

        return message[(startIndex + marker.Length)..endIndex].Trim();
    }
}
