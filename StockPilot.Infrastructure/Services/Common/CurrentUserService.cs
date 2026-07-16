using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using StockPilot.Application.Common.Models;
using StockPilot.Application.Common.Services;
using StockPilot.Domain.Identity;

namespace StockPilot.Infrastructure.Services.Common;

public class CurrentUserService : ICurrentUserService
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly UserManager<ApplicationUser> _userManager;

    public CurrentUserService(IHttpContextAccessor httpContextAccessor, UserManager<ApplicationUser> userManager)
    {
        _httpContextAccessor = httpContextAccessor;
        _userManager = userManager;
    }

    public async Task<CurrentUserContextDto> GetCurrentUserAsync(CancellationToken cancellationToken = default)
    {
        var httpContext = _httpContextAccessor.HttpContext;
        var correlationId = httpContext?.TraceIdentifier ?? Guid.NewGuid().ToString("N");

        if (httpContext?.User?.Identity?.IsAuthenticated != true)
        {
            return new CurrentUserContextDto
            {
                CorrelationId = correlationId
            };
        }

        var user = await _userManager.GetUserAsync(httpContext.User);
        var userName = !string.IsNullOrWhiteSpace(user?.FullName)
            ? user!.FullName
            : user?.UserName ?? httpContext.User.Identity?.Name ?? "System";

        return new CurrentUserContextDto
        {
            UserId = user?.Id,
            UserName = userName,
            RoleName = httpContext.User.FindFirstValue(ClaimTypes.Role) ?? "System",
            CorrelationId = correlationId
        };
    }
}
