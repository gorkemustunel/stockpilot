using StockPilot.Application.GlobalSearch.Dtos;

namespace StockPilot.Application.GlobalSearch.Services;

public interface IGlobalSearchService
{
    Task<GlobalSearchResponseDto> SearchAsync(
        string query,
        int userId,
        string roleName,
        int maxResultsPerGroup = 5,
        CancellationToken cancellationToken = default);
}
