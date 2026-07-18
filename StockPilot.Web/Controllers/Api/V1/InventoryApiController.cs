using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using StockPilot.Application.StockMovements.Dtos;
using StockPilot.Application.StockMovements.Services;
using StockPilot.Application.Stocks.Dtos;
using StockPilot.Application.Stocks.Services;
using StockPilot.Shared.Constants;

namespace StockPilot.Web.Controllers.Api.V1;

[Route("api/v1/inventory")]
[EnableRateLimiting("api")]
public class InventoryApiController : ApiV1ControllerBase
{
    private readonly IStockService _stockService;
    private readonly IStockMovementService _stockMovementService;

    public InventoryApiController(IStockService stockService, IStockMovementService stockMovementService)
    {
        _stockService = stockService;
        _stockMovementService = stockMovementService;
    }

    [HttpGet]
    [Authorize(Roles = $"{RoleConstants.Admin},{RoleConstants.Manager},{RoleConstants.Warehouse}")]
    [ProducesResponseType(typeof(StockPilot.Shared.Models.PagedResult<StockListDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get([FromQuery] StockFilterDto filter, CancellationToken cancellationToken)
    {
        _ = cancellationToken;
        return Ok(await _stockService.GetPagedAsync(filter));
    }

    [HttpGet("critical")]
    [Authorize(Roles = $"{RoleConstants.Admin},{RoleConstants.Manager},{RoleConstants.Warehouse}")]
    [ProducesResponseType(typeof(StockPilot.Shared.Models.PagedResult<StockListDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCritical([FromQuery] StockFilterDto filter, CancellationToken cancellationToken)
    {
        _ = cancellationToken;
        filter.IsCritical = true;
        return Ok(await _stockService.GetPagedAsync(filter));
    }

    [HttpPost("movements")]
    [Authorize(Roles = $"{RoleConstants.Admin},{RoleConstants.Manager},{RoleConstants.Warehouse}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> CreateMovement([FromBody] CreateStockMovementDto dto, CancellationToken cancellationToken)
    {
        _ = cancellationToken;
        var result = await _stockMovementService.CreateAsync(dto);
        return result.Succeeded ? Ok(new { message = result.Message }) : MapOperationResult(result);
    }
}
