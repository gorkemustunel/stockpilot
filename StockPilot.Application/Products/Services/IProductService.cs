using StockPilot.Application.Products.Dtos;
using StockPilot.Shared.Models;

namespace StockPilot.Application.Products.Services;

public interface IProductService
{
    Task<PagedResult<ProductListDto>> GetPagedAsync(ProductFilterDto filter);
    Task<OperationResult> CreateAsync(CreateProductDto dto);
    Task<ProductImportSaveResultDto> ImportAsync(ImportProductCommandDto dto);
    Task<UpdateProductDto?> GetForUpdateAsync(int id);
    Task<OperationResult> UpdateAsync(UpdateProductDto dto);
    Task<ProductDetailDto?> GetDetailAsync(int id);
    Task<OperationResult> SoftDeleteAsync(int id);
    Task<PagedResult<ProductListDto>> GetDeletedPagedAsync(ProductFilterDto filter);
    Task<OperationResult> RestoreAsync(int id);
}
