using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using StockPilot.Application.Dashboard.Services;

namespace StockPilot.Web.Controllers.Api.V1;

[Route("api/v1/dashboard")]
[EnableRateLimiting("api")]
public class DashboardApiController : ApiV1ControllerBase
{
    private readonly IDashboardService _dashboardService;
    private readonly IBusinessInsightService _businessInsightService;

    public DashboardApiController(IDashboardService dashboardService, IBusinessInsightService businessInsightService)
    {
        _dashboardService = dashboardService;
        _businessInsightService = businessInsightService;
    }

    [HttpGet("summary")]
    [ProducesResponseType(typeof(StockPilot.Application.Dashboard.DashboardSummaryDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Summary(CancellationToken cancellationToken)
    {
        var summary = await _dashboardService.GetDashboardAsync(CurrentUserId, CurrentUserName, CurrentRole, cancellationToken);
        return Ok(summary);
    }

    [HttpGet("insights")]
    [ProducesResponseType(typeof(IReadOnlyList<StockPilot.Application.Dashboard.BusinessInsightDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Insights(CancellationToken cancellationToken)
    {
        var insights = await _businessInsightService.GetInsightsAsync(CurrentUserId, CurrentRole, cancellationToken);
        return Ok(insights);
    }
}
