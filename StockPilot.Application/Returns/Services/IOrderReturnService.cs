using StockPilot.Application.Returns.Dtos;
using StockPilot.Shared.Models;

namespace StockPilot.Application.Returns.Services;

public interface IOrderReturnService
{
    Task<PagedResult<ReturnListDto>> GetPagedAsync(ReturnFilterDto filter);
    Task<OperationResult> CreateAsync(CreateReturnDto dto);
    Task<ReturnDetailDto?> GetDetailAsync(int id);
    Task<IReadOnlyList<ReturnStatusTransitionDto>> GetAllowedStatusTransitionsAsync(int returnHeaderId);
    Task<OperationResult> ChangeStatusAsync(ChangeReturnStatusDto dto);
    Task<OperationResult> UpdateItemConditionsAsync(int returnHeaderId, byte[] rowVersion, IReadOnlyList<UpdateReturnItemConditionDto> items);
}
