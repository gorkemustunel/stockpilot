using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace StockPilot.Web.Hubs;

[Authorize]
public class NotificationsHub : Hub
{
}
