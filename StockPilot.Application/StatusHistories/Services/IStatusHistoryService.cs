using StockPilot.Application.StatusHistories.Dtos;
using StockPilot.Domain.Enums;

namespace StockPilot.Application.StatusHistories.Services;

public interface IStatusHistoryService
{
    Task RecordOrderStatusChangeAsync(int entityId, OrderStatus oldStatus, OrderStatus newStatus, string? note, CancellationToken cancellationToken = default);
    Task RecordReturnStatusChangeAsync(int entityId, ReturnStatus oldStatus, ReturnStatus newStatus, string? note, CancellationToken cancellationToken = default);
    Task RecordPurchaseOrderStatusChangeAsync(int entityId, PurchaseOrderStatus oldStatus, PurchaseOrderStatus newStatus, string? note, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<StatusHistoryTimelineDto>> GetOrderTimelineAsync(int entityId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<StatusHistoryTimelineDto>> GetReturnTimelineAsync(int entityId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<StatusHistoryTimelineDto>> GetPurchaseOrderTimelineAsync(int entityId, CancellationToken cancellationToken = default);
}
