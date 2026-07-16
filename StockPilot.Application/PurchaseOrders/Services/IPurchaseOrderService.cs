using StockPilot.Application.PurchaseOrders.Dtos;
using StockPilot.Shared.Models;

namespace StockPilot.Application.PurchaseOrders.Services;

public interface IPurchaseOrderService
{
    Task<PagedResult<PurchaseOrderListDto>> GetPagedAsync(PurchaseOrderFilterDto filter);
    Task<PurchaseOrderDashboardDto> GetDashboardMetricsAsync();
    Task<OperationResult> CreateAsync(CreatePurchaseOrderDto dto);
    Task<UpdatePurchaseOrderDto?> GetForUpdateAsync(int id);
    Task<OperationResult> UpdateAsync(UpdatePurchaseOrderDto dto);
    Task<PurchaseOrderDetailDto?> GetDetailAsync(int id);
    Task<IReadOnlyList<PurchaseOrderStatusTransitionDto>> GetAllowedStatusTransitionsAsync(int id);
    Task<OperationResult> ChangeStatusAsync(ChangePurchaseOrderStatusDto dto);
}
