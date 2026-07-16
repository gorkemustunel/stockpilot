using StockPilot.Application.Common.Models;

namespace StockPilot.Application.Common.Services;

public interface ICurrentUserService
{
    Task<CurrentUserContextDto> GetCurrentUserAsync(CancellationToken cancellationToken = default);
}
