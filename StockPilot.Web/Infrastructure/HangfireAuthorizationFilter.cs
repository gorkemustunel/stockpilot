using Hangfire.Dashboard;
using Hangfire.AspNetCore;
using Microsoft.AspNetCore.Http;
using StockPilot.Shared.Constants;

namespace StockPilot.Web.Infrastructure;

public class HangfireAuthorizationFilter : IDashboardAuthorizationFilter
{
    public bool Authorize(DashboardContext context)
    {
        var httpContext = context.GetHttpContext();
        return httpContext.User.Identity?.IsAuthenticated == true &&
               httpContext.User.IsInRole(RoleConstants.Admin);
    }
}
