using StockPilot.Application.Brands.Dtos;
using StockPilot.Shared.Models;

namespace StockPilot.Application.Brands.Services;

public interface IBrandService
{
    Task<PagedResult<BrandListDto>> GetPagedAsync(BrandFilterDto filter);
    Task<OperationResult> CreateAsync(CreateBrandDto dto);
    Task<UpdateBrandDto?> GetForUpdateAsync(int id);
    Task<OperationResult> UpdateAsync(UpdateBrandDto dto);
    Task<OperationResult> SoftDeleteAsync(int id);
    Task<PagedResult<BrandListDto>> GetDeletedPagedAsync(BrandFilterDto filter);
    Task<OperationResult> RestoreAsync(int id);
    Task<BrandDetailDto?> GetDetailAsync(int id);
}
