using StockPilot.Application.Suppliers.Dtos;
using StockPilot.Shared.Models;

namespace StockPilot.Application.Suppliers.Services;

public interface ISupplierService
{
    Task<PagedResult<SupplierListDto>> GetPagedAsync(SupplierFilterDto filter);
    Task<OperationResult> CreateAsync(CreateSupplierDto dto);
    Task<SupplierImportSaveResultDto> SaveFromImportAsync(
        ImportSupplierCommandDto dto,
        CancellationToken cancellationToken = default);
    Task<UpdateSupplierDto?> GetForUpdateAsync(int id);
    Task<OperationResult> UpdateAsync(UpdateSupplierDto dto);
    Task<OperationResult> SoftDeleteAsync(int id);
    Task<PagedResult<SupplierListDto>> GetDeletedPagedAsync(SupplierFilterDto filter);
    Task<OperationResult> RestoreAsync(int id);
    Task<SupplierDetailDto?> GetDetailAsync(int id);
}
