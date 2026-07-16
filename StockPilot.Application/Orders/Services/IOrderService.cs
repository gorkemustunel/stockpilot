using StockPilot.Application.Orders.Dtos;
using StockPilot.Shared.Models;

namespace StockPilot.Application.Orders.Services;

public interface IOrderService
{
    Task<PagedResult<OrderListDto>> GetPagedAsync(OrderFilterDto filter);
    Task<OperationResult> CreateAsync(CreateOrderDto dto);
    Task<OrderDetailDto?> GetDetailAsync(int id);
    Task<UpdateOrderDto?> GetForUpdateAsync(int id);
    Task<OperationResult> UpdateAsync(UpdateOrderDto dto);
    Task<IReadOnlyList<OrderStatusTransitionDto>> GetAllowedStatusTransitionsAsync(int id);
    Task<OperationResult> ChangeStatusAsync(ChangeOrderStatusDto dto);
}
