using StockPilot.Application.Stocks.Dtos;
using StockPilot.Shared.Models;

namespace StockPilot.Application.Stocks.Services;

public interface IStockService
{
    Task<PagedResult<StockListDto>> GetPagedAsync(StockFilterDto filter);
    Task<StockDetailDto?> GetDetailAsync(int id);
}
