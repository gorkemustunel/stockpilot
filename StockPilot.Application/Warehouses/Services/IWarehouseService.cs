using StockPilot.Application.Warehouses.Dtos;
using StockPilot.Shared.Models;

namespace StockPilot.Application.Warehouses.Services;

public interface IWarehouseService
{
    Task<PagedResult<WarehouseListDto>> GetPagedAsync(WarehouseFilterDto filter);
    Task<OperationResult> CreateAsync(CreateWarehouseDto dto);
    Task<UpdateWarehouseDto?> GetForUpdateAsync(int id);
    Task<OperationResult> UpdateAsync(UpdateWarehouseDto dto);
    Task<WarehouseDetailDto?> GetDetailAsync(int id);
    Task<OperationResult> SoftDeleteAsync(int id);
    Task<PagedResult<WarehouseListDto>> GetDeletedPagedAsync(WarehouseFilterDto filter);
    Task<OperationResult> RestoreAsync(int id);
}
