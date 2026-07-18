using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using StockPilot.Application.InventoryForecasts.Dtos;
using StockPilot.Application.InventoryForecasts.Services;
using StockPilot.Shared.Constants;

namespace StockPilot.Web.Controllers.Api.V1;

[Route("api/v1/forecasts")]
[EnableRateLimiting("api")]
public class ForecastsApiController : ApiV1ControllerBase
{
    private readonly IInventoryForecastService _forecastService;

    public ForecastsApiController(IInventoryForecastService forecastService)
    {
        _forecastService = forecastService;
    }

    [HttpGet]
    [Authorize(Roles = $"{RoleConstants.Admin},{RoleConstants.Manager},{RoleConstants.Warehouse},{RoleConstants.Accounting},{RoleConstants.Sales}")]
    [ProducesResponseType(typeof(StockPilot.Shared.Models.PagedResult<InventoryForecastDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetForecasts([FromQuery] ForecastFilterDto filter, CancellationToken cancellationToken)
    {
        return Ok(await _forecastService.GetForecastsAsync(filter, cancellationToken));
    }

    [HttpGet("summary")]
    [Authorize(Roles = $"{RoleConstants.Admin},{RoleConstants.Manager},{RoleConstants.Warehouse},{RoleConstants.Accounting}")]
    [ProducesResponseType(typeof(ForecastSummaryDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSummary([FromQuery] ForecastFilterDto filter, CancellationToken cancellationToken)
    {
        return Ok(await _forecastService.GetSummaryAsync(filter, cancellationToken));
    }

    [HttpGet("reorder-recommendations")]
    [Authorize(Roles = $"{RoleConstants.Admin},{RoleConstants.Manager},{RoleConstants.Accounting}")]
    [ProducesResponseType(typeof(StockPilot.Shared.Models.PagedResult<InventoryForecastDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetReorderRecommendations([FromQuery] ForecastFilterDto filter, CancellationToken cancellationToken)
    {
        return Ok(await _forecastService.GetReorderRecommendationsAsync(filter, cancellationToken));
    }

    [HttpGet("products/{productId:int}")]
    [Authorize(Roles = $"{RoleConstants.Admin},{RoleConstants.Manager},{RoleConstants.Warehouse},{RoleConstants.Accounting},{RoleConstants.Sales}")]
    [ProducesResponseType(typeof(InventoryForecastDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetProduct(int productId, [FromQuery] int? warehouseId, CancellationToken cancellationToken)
    {
        var forecast = await _forecastService.GetProductForecastAsync(productId, warehouseId, cancellationToken);
        return forecast is null ? NotFoundProblem() : Ok(forecast);
    }

    [HttpPost("refresh")]
    [Authorize(Roles = $"{RoleConstants.Admin},{RoleConstants.Manager}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Refresh(CancellationToken cancellationToken)
    {
        await _forecastService.RefreshForecastAsync(cancellationToken);
        return Ok(new { message = "Forecast refresh tetiklendi." });
    }
}
