using StockPilot.Application.StockMovements.Dtos;
using StockPilot.Shared.Models;

namespace StockPilot.Application.StockMovements.Services;

public interface IStockMovementService
{
    Task<PagedResult<StockMovementListDto>> GetPagedAsync(StockMovementFilterDto filter);
    Task<OperationResult> CreateAsync(CreateStockMovementDto dto);
    Task<OperationResult> ApplyAdjustmentAsync(CreateStockMovementDto dto);
    Task<OperationResult> CreateOrderShipmentAsync(string orderNo, int productId, int quantity, DateTime movementDate);
    Task<OperationResult> CreatePurchaseReceiptAsync(int productId, int warehouseId, decimal quantity, string purchaseOrderNumber, DateTime movementDate);
    Task<OperationResult> CreatePurchaseReceiptSafeAsync(int productId, int warehouseId, decimal quantity, string purchaseOrderNumber, DateTime movementDate);
    Task<OperationResult> CreateReturnReceiptAsync(int productId, int warehouseId, decimal quantity, string returnNo, DateTime movementDate);
    Task<StockMovementDetailDto?> GetDetailAsync(int id);
}
