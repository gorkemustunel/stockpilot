using Microsoft.EntityFrameworkCore;
using StockPilot.Application.Common.Services;
using StockPilot.Application.Orders;
using StockPilot.Application.PurchaseOrders;
using StockPilot.Application.Returns;
using StockPilot.Application.StatusHistories.Dtos;
using StockPilot.Application.StatusHistories.Services;
using StockPilot.Domain.Entities;
using StockPilot.Domain.Enums;
using StockPilot.Infrastructure.Persistence;

namespace StockPilot.Infrastructure.Services.StatusHistories;

public class StatusHistoryService : IStatusHistoryService
{
    private readonly AppDbContext _context;
    private readonly ICurrentUserService _currentUserService;

    public StatusHistoryService(AppDbContext context, ICurrentUserService currentUserService)
    {
        _context = context;
        _currentUserService = currentUserService;
    }

    public async Task RecordOrderStatusChangeAsync(int entityId, OrderStatus oldStatus, OrderStatus newStatus, string? note, CancellationToken cancellationToken = default)
    {
        var actor = await _currentUserService.GetCurrentUserAsync(cancellationToken);
        var now = DateTime.UtcNow;

        _context.OrderStatusHistories.Add(new OrderStatusHistory
        {
            EntityId = entityId,
            OldStatus = OrderStatusWorkflow.GetCode(oldStatus),
            NewStatus = OrderStatusWorkflow.GetCode(newStatus),
            ChangedByUserId = actor.UserId,
            ChangedByUserName = actor.UserName,
            Note = NormalizeNote(note),
            ChangedDateUtc = now,
            CorrelationId = actor.CorrelationId,
            CreatedDate = now,
            UpdatedDate = now
        });
    }

    public async Task RecordReturnStatusChangeAsync(int entityId, ReturnStatus oldStatus, ReturnStatus newStatus, string? note, CancellationToken cancellationToken = default)
    {
        var actor = await _currentUserService.GetCurrentUserAsync(cancellationToken);
        var now = DateTime.UtcNow;

        _context.ReturnStatusHistories.Add(new ReturnStatusHistory
        {
            EntityId = entityId,
            OldStatus = ReturnStatusWorkflow.Normalize(oldStatus).ToString(),
            NewStatus = ReturnStatusWorkflow.Normalize(newStatus).ToString(),
            ChangedByUserId = actor.UserId,
            ChangedByUserName = actor.UserName,
            Note = NormalizeNote(note),
            ChangedDateUtc = now,
            CorrelationId = actor.CorrelationId,
            CreatedDate = now,
            UpdatedDate = now
        });
    }

    public async Task RecordPurchaseOrderStatusChangeAsync(int entityId, PurchaseOrderStatus oldStatus, PurchaseOrderStatus newStatus, string? note, CancellationToken cancellationToken = default)
    {
        var actor = await _currentUserService.GetCurrentUserAsync(cancellationToken);
        var now = DateTime.UtcNow;

        _context.PurchaseOrderStatusHistories.Add(new PurchaseOrderStatusHistory
        {
            EntityId = entityId,
            OldStatus = PurchaseOrderStatusWorkflow.Normalize(oldStatus).ToString(),
            NewStatus = PurchaseOrderStatusWorkflow.Normalize(newStatus).ToString(),
            ChangedByUserId = actor.UserId,
            ChangedByUserName = actor.UserName,
            Note = NormalizeNote(note),
            ChangedDateUtc = now,
            CorrelationId = actor.CorrelationId,
            CreatedDate = now,
            UpdatedDate = now
        });
    }

    public async Task<IReadOnlyList<StatusHistoryTimelineDto>> GetOrderTimelineAsync(int entityId, CancellationToken cancellationToken = default)
    {
        var rows = await _context.OrderStatusHistories
            .AsNoTracking()
            .Where(x => x.EntityId == entityId)
            .OrderByDescending(x => x.ChangedDateUtc)
            .ThenByDescending(x => x.Id)
            .Take(20)
            .ToListAsync(cancellationToken);

        return rows
            .Select(x => BuildOrderTimelineRow(x))
            .ToList();
    }

    public async Task<IReadOnlyList<StatusHistoryTimelineDto>> GetReturnTimelineAsync(int entityId, CancellationToken cancellationToken = default)
    {
        var rows = await _context.ReturnStatusHistories
            .AsNoTracking()
            .Where(x => x.EntityId == entityId)
            .OrderByDescending(x => x.ChangedDateUtc)
            .ThenByDescending(x => x.Id)
            .Take(20)
            .ToListAsync(cancellationToken);

        return rows
            .Select(x => BuildReturnTimelineRow(x))
            .ToList();
    }

    public async Task<IReadOnlyList<StatusHistoryTimelineDto>> GetPurchaseOrderTimelineAsync(int entityId, CancellationToken cancellationToken = default)
    {
        var rows = await _context.PurchaseOrderStatusHistories
            .AsNoTracking()
            .Where(x => x.EntityId == entityId)
            .OrderByDescending(x => x.ChangedDateUtc)
            .ThenByDescending(x => x.Id)
            .Take(20)
            .ToListAsync(cancellationToken);

        return rows
            .Select(x => BuildPurchaseOrderTimelineRow(x))
            .ToList();
    }

    private static StatusHistoryTimelineDto BuildOrderTimelineRow(OrderStatusHistory history)
    {
        var oldStatus = OrderStatusWorkflow.ParseCode(history.OldStatus) ?? OrderStatus.New;
        var newStatus = OrderStatusWorkflow.ParseCode(history.NewStatus) ?? OrderStatus.New;
        return new StatusHistoryTimelineDto
        {
            EntityId = history.EntityId,
            OldStatus = history.OldStatus,
            NewStatus = history.NewStatus,
            OldStatusDisplayName = OrderStatusWorkflow.GetDisplayName(oldStatus),
            NewStatusDisplayName = OrderStatusWorkflow.GetDisplayName(newStatus),
            ChangedByUserId = history.ChangedByUserId,
            ChangedByUserName = history.ChangedByUserName,
            Note = history.Note,
            ChangedDateUtc = history.ChangedDateUtc,
            CorrelationId = history.CorrelationId
        };
    }

    private static StatusHistoryTimelineDto BuildReturnTimelineRow(ReturnStatusHistory history)
    {
        var oldStatus = Enum.TryParse<ReturnStatus>(history.OldStatus, true, out var parsedOld) ? ReturnStatusWorkflow.Normalize(parsedOld) : ReturnStatus.Pending;
        var newStatus = Enum.TryParse<ReturnStatus>(history.NewStatus, true, out var parsedNew) ? ReturnStatusWorkflow.Normalize(parsedNew) : ReturnStatus.Pending;
        return new StatusHistoryTimelineDto
        {
            EntityId = history.EntityId,
            OldStatus = history.OldStatus,
            NewStatus = history.NewStatus,
            OldStatusDisplayName = ReturnStatusWorkflow.GetDisplayName(oldStatus),
            NewStatusDisplayName = ReturnStatusWorkflow.GetDisplayName(newStatus),
            ChangedByUserId = history.ChangedByUserId,
            ChangedByUserName = history.ChangedByUserName,
            Note = history.Note,
            ChangedDateUtc = history.ChangedDateUtc,
            CorrelationId = history.CorrelationId
        };
    }

    private static StatusHistoryTimelineDto BuildPurchaseOrderTimelineRow(PurchaseOrderStatusHistory history)
    {
        var oldStatus = Enum.TryParse<PurchaseOrderStatus>(history.OldStatus, true, out var parsedOld) ? PurchaseOrderStatusWorkflow.Normalize(parsedOld) : PurchaseOrderStatus.Draft;
        var newStatus = Enum.TryParse<PurchaseOrderStatus>(history.NewStatus, true, out var parsedNew) ? PurchaseOrderStatusWorkflow.Normalize(parsedNew) : PurchaseOrderStatus.Draft;
        return new StatusHistoryTimelineDto
        {
            EntityId = history.EntityId,
            OldStatus = history.OldStatus,
            NewStatus = history.NewStatus,
            OldStatusDisplayName = PurchaseOrderStatusWorkflow.GetDisplayName(oldStatus),
            NewStatusDisplayName = PurchaseOrderStatusWorkflow.GetDisplayName(newStatus),
            ChangedByUserId = history.ChangedByUserId,
            ChangedByUserName = history.ChangedByUserName,
            Note = history.Note,
            ChangedDateUtc = history.ChangedDateUtc,
            CorrelationId = history.CorrelationId
        };
    }

    private static string? NormalizeNote(string? note)
    {
        var trimmed = note?.Trim();
        return string.IsNullOrWhiteSpace(trimmed) ? null : trimmed;
    }
}
