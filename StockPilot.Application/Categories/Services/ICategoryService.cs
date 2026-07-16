using StockPilot.Application.Categories.Dtos;
using StockPilot.Shared.Models;

namespace StockPilot.Application.Categories.Services;

public interface ICategoryService
{
    Task<PagedResult<CategoryListDto>> GetPagedAsync(CategoryFilterDto filter);
    Task<PagedResult<CategoryListDto>> GetDeletedPagedAsync(CategoryFilterDto filter);
    Task<CategoryDetailDto?> GetDetailAsync(int id);
    Task<OperationResult> CreateAsync(CreateCategoryDto dto);
    Task<UpdateCategoryDto?> GetForUpdateAsync(int id);
    Task<OperationResult> UpdateAsync(UpdateCategoryDto dto);
    Task<OperationResult> SoftDeleteAsync(int id);
    Task<OperationResult> RestoreAsync(int id);
}
