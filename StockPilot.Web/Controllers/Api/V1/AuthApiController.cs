using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using StockPilot.Application.Authentication.Dtos;
using StockPilot.Application.Authentication.Services;

namespace StockPilot.Web.Controllers.Api.V1;

[ApiController]
[Route("api/v1/auth")]
public class AuthApiController : ApiV1ControllerBase
{
    private readonly IAuthTokenService _authTokenService;

    public AuthApiController(IAuthTokenService authTokenService)
    {
        _authTokenService = authTokenService;
    }

    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [HttpPost("login")]
    [ProducesResponseType(typeof(ApiTokenResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login([FromBody] ApiLoginRequestDto dto, CancellationToken cancellationToken)
    {
        try
        {
            var token = await _authTokenService.LoginAsync(dto, cancellationToken);
            return Ok(token);
        }
        catch (UnauthorizedAccessException ex)
        {
            return UnauthorizedProblem(ex.Message);
        }
    }

    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [HttpPost("refresh")]
    [ProducesResponseType(typeof(ApiTokenResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Refresh([FromBody] ApiRefreshRequestDto dto, CancellationToken cancellationToken)
    {
        try
        {
            var token = await _authTokenService.RefreshAsync(dto, cancellationToken);
            return Ok(token);
        }
        catch (UnauthorizedAccessException ex)
        {
            return UnauthorizedProblem(ex.Message);
        }
    }

    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [HttpPost("revoke")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Revoke([FromBody] ApiRevokeRequestDto dto, CancellationToken cancellationToken)
    {
        var revoked = await _authTokenService.RevokeAsync(dto, cancellationToken);
        if (!revoked)
        {
            return UnauthorizedProblem("Gecersiz yenileme tokeni.");
        }

        return NoContent();
    }
}
