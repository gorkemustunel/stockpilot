using System.Data;
using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using StockPilot.Application.Audits.Dtos;
using StockPilot.Application.Audits.Services;
using StockPilot.Application.Common.Services;
using StockPilot.Application.Dashboard;
using StockPilot.Application.Dashboard.Services;
using StockPilot.Application.Notifications.Dtos;
using StockPilot.Application.Notifications.Services;
using StockPilot.Application.Orders;
using StockPilot.Application.Returns;
using StockPilot.Application.Returns.Dtos;
using StockPilot.Application.Returns.Services;
using StockPilot.Application.StatusHistories.Services;
using StockPilot.Application.StockMovements.Services;
using StockPilot.Application.Workflows.Dtos;
using StockPilot.Application.Workflows.Services;
using StockPilot.Domain.Entities;
using StockPilot.Domain.Enums;
using StockPilot.Infrastructure.Persistence;
using StockPilot.Infrastructure.Services.Dashboard;
using StockPilot.Shared.Constants;
using StockPilot.Infrastructure.Services.Notifications;
using StockPilot.Shared.Models;

namespace StockPilot.Infrastructure.Services.Returns;

public class OrderReturnService : IOrderReturnService
{
    private const string InvalidTransitionMessage = "Bu iade icin secilen durum gecisine izin verilmiyor.";
    private readonly IAuditService _auditService;
    private readonly AppDbContext _context;
    private readonly INotificationService _notificationService;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IDashboardBroadcaster _dashboardBroadcaster;
    private readonly IStockMovementService _stockMovementService;
    private readonly ICacheInvalidationService? _cacheInvalidationService;
    private readonly IStatusHistoryService? _statusHistoryService;
    private readonly IWorkflowService _workflowService;

    public OrderReturnService(
        AppDbContext context,
        IHttpContextAccessor httpContextAccessor,
        IStockMovementService stockMovementService,
        IAuditService auditService,
        INotificationService notificationService,
        IDashboardBroadcaster dashboardBroadcaster,
        IWorkflowService workflowService,
        IStatusHistoryService? statusHistoryService = null,
        ICacheInvalidationService? cacheInvalidationService = null)
    {
        _context = context;
        _httpContextAccessor = httpContextAccessor;
        _stockMovementService = stockMovementService;
        _auditService = auditService;
        _notificationService = notificationService;
        _dashboardBroadcaster = dashboardBroadcaster;
        _statusHistoryService = statusHistoryService;
        _cacheInvalidationService = cacheInvalidationService;
        _workflowService = workflowService;
    }

    public OrderReturnService(
        AppDbContext context,
        IHttpContextAccessor httpContextAccessor,
        IStockMovementService stockMovementService,
        IAuditService auditService,
        INotificationService notificationService,
        IWorkflowService workflowService,
        IStatusHistoryService? statusHistoryService = null)
        : this(context, httpContextAccessor, stockMovementService, auditService, notificationService, NullDashboardBroadcaster.Instance, workflowService, statusHistoryService)
    {
    }

    public OrderReturnService(
        AppDbContext context,
        IHttpContextAccessor httpContextAccessor,
        IStockMovementService stockMovementService,
        IAuditService auditService,
        IWorkflowService workflowService)
        : this(context, httpContextAccessor, stockMovementService, auditService, NullNotificationService.Instance, workflowService, null)
    {
    }

    public async Task<PagedResult<ReturnListDto>> GetPagedAsync(ReturnFilterDto filter)
    {
        var page = filter.Page <= 0 ? 1 : filter.Page;
        var pageSize = filter.PageSize <= 0 ? 10 : filter.PageSize;
        var searchTerm = filter.SearchTerm?.Trim();

        var query = _context.ReturnHeaders
            .AsNoTracking()
            .Include(x => x.Order)
                .ThenInclude(x => x.Customer)
            .Include(x => x.Items)
            .AsQueryable();

        if (filter.DateFrom.HasValue)
        {
            var fromDate = filter.DateFrom.Value.Date;
            query = query.Where(x => x.CreatedDate >= fromDate);
        }

        if (filter.DateTo.HasValue)
        {
            var toDateExclusive = filter.DateTo.Value.Date.AddDays(1);
            query = query.Where(x => x.CreatedDate < toDateExclusive);
        }

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            query = query.Where(x =>
                x.ReturnNo.Contains(searchTerm) ||
                x.Order.OrderNumber.Contains(searchTerm) ||
                x.Order.Customer.FullName.Contains(searchTerm));
        }

        if (!string.IsNullOrWhiteSpace(filter.Status))
        {
            if (filter.Status.Equals("Completed", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(x =>
                    x.Status == ReturnStatus.AddedToStock ||
                    x.Status == ReturnStatus.Scrapped);
            }
            else if (Enum.TryParse<ReturnStatus>(filter.Status, true, out var parsedStatus))
            {
                if (parsedStatus == ReturnStatus.Pending)
                {
                    query = query.Where(x => x.Status == ReturnStatus.Pending || (int)x.Status == 0);
                }
                else
                {
                    query = query.Where(x => x.Status == parsedStatus);
                }
            }
        }

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderByDescending(x => x.CreatedDate)
            .ThenByDescending(x => x.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new ReturnListDto
            {
                Id = x.Id,
                ReturnNo = x.ReturnNo,
                OrderNo = x.Order.OrderNumber,
                CustomerName = x.Order.Customer.FullName,
                Status = ReturnStatusWorkflow.GetDisplayName(x.Status),
                ItemCount = x.Items.Count,
                TotalQuantity = x.Items.Sum(i => i.Quantity),
                CreatedDate = x.CreatedDate
            })
            .ToListAsync();

        return new PagedResult<ReturnListDto>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = totalCount == 0 ? 1 : (int)Math.Ceiling(totalCount / (double)pageSize)
        };
    }

    public async Task<OperationResult> CreateAsync(CreateReturnDto dto)
    {
        dto.Items ??= [];

        var selectedItems = dto.Items
            .Where(x => x.OrderItemId > 0 && x.Quantity > 0)
            .ToList();

        if (dto.OrderId <= 0)
        {
            return OperationResult.Failure("Iade olusturulamadi.", "Teslim edilmis bir siparis secmelisiniz.");
        }

        if (selectedItems.Count == 0)
        {
            return OperationResult.Failure("Iade olusturulamadi.", "Iadede en az 1 urun secilmelidir.");
        }

        if (selectedItems.GroupBy(x => x.OrderItemId).Any(x => x.Count() > 1))
        {
            return OperationResult.Failure("Iade olusturulamadi.", "Ayni siparis kalemi bir iade icinde birden fazla kez gonderilemez.");
        }

        for (var attempt = 0; attempt < 3; attempt++)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            try
            {
                var order = await _context.Orders
                    .AsNoTracking()
                    .Include(x => x.OrderItems)
                    .FirstOrDefaultAsync(x => x.Id == dto.OrderId);

                if (order is null)
                {
                    await transaction.RollbackAsync();
                    return OperationResult.Failure("Iade olusturulamadi.", "Siparis bulunamadi.");
                }

                if (OrderStatusWorkflow.Normalize(order.Status) != OrderStatus.Delivered)
                {
                    await transaction.RollbackAsync();
                    return OperationResult.Failure("Iade olusturulamadi.", "Sadece teslim edilmis siparislerden iade olusturulabilir.");
                }

                var orderItemMap = order.OrderItems.ToDictionary(x => x.Id);
                var duplicateProductLines = order.OrderItems
                    .GroupBy(x => x.ProductId)
                    .Where(x => x.Count() > 1)
                    .Select(x => x.Key)
                    .ToHashSet();

                var previousReturnsByOrderItem = await _context.ReturnItems
                    .AsNoTracking()
                    .Where(x => orderItemMap.Keys.Contains(x.OrderItemId) &&
                                ((int)x.ReturnHeader.Status == 0 ||
                                 x.ReturnHeader.Status == ReturnStatus.Pending ||
                                 x.ReturnHeader.Status == ReturnStatus.Approved ||
                                 x.ReturnHeader.Status == ReturnStatus.AddedToStock ||
                                 x.ReturnHeader.Status == ReturnStatus.Scrapped))
                    .GroupBy(x => x.OrderItemId)
                    .Select(x => new
                    {
                        OrderItemId = x.Key,
                        Quantity = x.Sum(i => i.Quantity)
                    })
                    .ToDictionaryAsync(x => x.OrderItemId, x => x.Quantity);

                foreach (var item in selectedItems)
                {
                    if (!orderItemMap.TryGetValue(item.OrderItemId, out var orderItem))
                    {
                        await transaction.RollbackAsync();
                        return OperationResult.Failure("Iade olusturulamadi.", "Secilen siparis kalemlerinden biri gecersiz.");
                    }

                    if (duplicateProductLines.Contains(orderItem.ProductId))
                    {
                        await transaction.RollbackAsync();
                        return OperationResult.Failure(
                            "Iade olusturulamadi.",
                            "Bu sipariste ayni urun birden fazla kalemde bulundugu icin iade limiti guvenli hesaplanamadi.");
                    }

                    if (item.Quantity > orderItem.Quantity)
                    {
                        await transaction.RollbackAsync();
                        return OperationResult.Failure("Iade olusturulamadi.", "Iade miktari siparisteki urun miktarini asamaz.");
                    }

                    var previousReturnedQuantity = previousReturnsByOrderItem.GetValueOrDefault(orderItem.Id);
                    var remainingReturnableQuantity = Math.Max(0, orderItem.Quantity - previousReturnedQuantity);
                    if (item.Quantity > remainingReturnableQuantity)
                    {
                        await transaction.RollbackAsync();
                        return OperationResult.Failure(
                            "Iade olusturulamadi.",
                            $"Bu urun icin iade edilebilir miktar asiliyor. Kalan iade edilebilir miktar: {remainingReturnableQuantity}");
                    }
                }

                var defaultReason = await GetOrCreateCanonicalReturnReasonAsync();
                var now = DateTime.UtcNow;
                var reason = string.IsNullOrWhiteSpace(dto.Reason) ? null : dto.Reason.Trim();
                var returnNo = await GenerateReturnNoAsync(now.Year);

                var header = new ReturnHeader
                {
                    ReturnNo = returnNo,
                    OrderId = order.Id,
                    ReturnReasonId = defaultReason.Id,
                    Status = ReturnStatus.Pending,
                    Description = reason,
                    CreatedByUserId = GetCurrentUserId(),
                    CreatedDate = now,
                    Items = selectedItems.Select(item =>
                    {
                        var orderItem = orderItemMap[item.OrderItemId];
                        return new ReturnItem
                        {
                            OrderItemId = orderItem.Id,
                            ProductId = orderItem.ProductId,
                            Quantity = item.Quantity,
                            ProductCondition = ProductCondition.OpenBox,
                            CreatedDate = now
                        };
                    }).ToList()
                };

                _context.ReturnHeaders.Add(header);
                await _context.SaveChangesAsync();
                await _auditService.WriteAsync(new AuditWriteDto
                {
                    EntityName = AuditEntities.Return,
                    EntityId = header.Id,
                    Action = AuditActions.Create,
                    NewValues = BuildReturnSnapshot(header),
                    AdditionalData = new
                    {
                        header.ReturnNo,
                        header.OrderId,
                        ItemCount = header.Items.Count,
                        TotalQuantity = header.Items.Sum(x => x.Quantity),
                        ReturnHeaderId = header.Id
                    }
                });
                await _workflowService.EnsureInstanceAsync(new WorkflowInstanceCommandDto
                {
                    EntityName = AuditEntities.Return,
                    EntityId = header.Id,
                    EntityDisplayName = header.ReturnNo,
                    WorkflowName = "Return Approval",
                    InitialStepKey = "Pending",
                    Priority = header.Items.Sum(x => x.Quantity) >= 10 ? "High" : "Normal"
                });
                await _notificationService.CreateAsync(new CreateNotificationDto
                {
                    Type = NotificationType.ReturnCreated,
                    Priority = NotificationPriority.High,
                    Channel = NotificationChannel.InApp,
                    Title = $"Yeni iade olusturuldu: {header.ReturnNo}",
                    Message = $"{header.ReturnNo} iadesi onaya gonderildi.",
                    EntityType = AuditEntities.Return,
                    EntityId = header.Id,
                    RecipientRoles = [RoleConstants.Admin, RoleConstants.Manager],
                    CreatedByUserId = header.CreatedByUserId,
                    CreatedBy = GetCurrentUserName(),
                    DeepLink = $"/Returns/Detail/{header.Id}"
                });
                await transaction.CommitAsync();
                await PublishCreateUpdateAsync(header);
                if (_cacheInvalidationService is not null)
                {
                    await _cacheInvalidationService.InvalidateReturnsAsync(CancellationToken.None);
                    await _cacheInvalidationService.InvalidateInventoryAsync(CancellationToken.None);
                    await _cacheInvalidationService.InvalidateDashboardAsync(CancellationToken.None);
                    await _cacheInvalidationService.InvalidateReportsAsync(CancellationToken.None);
                    await _cacheInvalidationService.InvalidateForecastsAsync(CancellationToken.None);
                }

                return OperationResult.Success($"Iade {header.ReturnNo} basariyla olusturuldu.");
            }
            catch (Exception ex) when (IsRetryableCreateException(ex) && attempt < 2)
            {
                await transaction.RollbackAsync();
                _context.ChangeTracker.Clear();
                await Task.Delay(50 * (attempt + 1));
            }
            catch (DbUpdateException ex) when (FindSqlException(ex) is { Number: 2601 or 2627 } && attempt < 2)
            {
                await transaction.RollbackAsync();
                _context.ChangeTracker.Clear();
                await Task.Delay(50 * (attempt + 1));
            }
            catch
            {
                await transaction.RollbackAsync();
                _context.ChangeTracker.Clear();
                throw;
            }
        }

        return OperationResult.Failure("Iade olusturulamadi.", "Eszamanli iade olusturma sirasinda gecici bir cakisma olustu. Lutfen tekrar deneyin.");
    }

    public async Task<ReturnDetailDto?> GetDetailAsync(int id)
    {
        var header = await _context.ReturnHeaders
            .AsNoTracking()
            .Include(x => x.Order)
                .ThenInclude(x => x.Customer)
            .Where(x => x.Id == id)
            .Select(x => new ReturnDetailDto
            {
                Id = x.Id,
                RowVersion = x.RowVersion,
                ReturnNo = x.ReturnNo,
                OrderNo = x.Order.OrderNumber,
                CustomerName = x.Order.Customer.FullName,
                Reason = x.Description,
                StatusCode = ReturnStatusWorkflow.Normalize(x.Status),
                Status = ReturnStatusWorkflow.GetDisplayName(x.Status),
                CreatedDate = x.CreatedDate,
                UpdatedDate = x.UpdatedDate
            })
            .FirstOrDefaultAsync();

        if (header is null)
        {
            return null;
        }

        var items = await _context.ReturnItems
            .AsNoTracking()
            .Where(x => x.ReturnHeaderId == id)
            .OrderBy(x => x.Id)
            .Select(x => new
            {
                x.Id,
                x.ProductId,
                x.Quantity,
                x.ProductCondition,
                OrderedQuantity = x.OrderItem.Quantity
            })
            .ToListAsync();

        var productIds = items.Select(x => x.ProductId).Distinct().ToList();
        var productMap = await _context.Products
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(x => productIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id);

        header.Items = items
            .Select(x => new ReturnItemDto
            {
                ReturnItemId = x.Id,
                ProductId = x.ProductId,
                SKU = productMap.TryGetValue(x.ProductId, out var product) ? product.SKU : "-",
                ProductName = productMap.TryGetValue(x.ProductId, out var productNameSource) ? productNameSource.Name : "Silinmis urun",
                OrderedQuantity = x.OrderedQuantity,
                ReturnQuantity = x.Quantity,
                ProductCondition = NormalizeProductCondition(x.ProductCondition),
                ProductConditionDisplayName = GetProductConditionDisplayName(x.ProductCondition)
            })
            .ToList();

        header.Timeline = _statusHistoryService is null
            ? []
            : await _statusHistoryService.GetReturnTimelineAsync(id);

        return header;
    }

    public async Task<IReadOnlyList<ReturnStatusTransitionDto>> GetAllowedStatusTransitionsAsync(int returnHeaderId)
    {
        var status = await _context.ReturnHeaders
            .AsNoTracking()
            .Where(x => x.Id == returnHeaderId)
            .Select(x => (ReturnStatus?)x.Status)
            .FirstOrDefaultAsync();

        if (!status.HasValue)
        {
            return [];
        }

        var normalizedStatus = ReturnStatusWorkflow.Normalize(status.Value);
        var canReview = CanReviewReturns();
        var canWarehouseAction = CanHandleWarehouseReturnActions();

        var transitions = new List<ReturnStatusTransitionDto>();
        foreach (var nextStatus in ReturnStatusWorkflow.GetAllowedTransitions(normalizedStatus))
        {
            var isAllowed = nextStatus switch
            {
                ReturnStatus.Approved or ReturnStatus.Rejected => canReview,
                ReturnStatus.AddedToStock or ReturnStatus.Scrapped => canWarehouseAction,
                _ => false
            };

            transitions.Add(new ReturnStatusTransitionDto
            {
                Status = nextStatus,
                DisplayName = ReturnStatusWorkflow.GetDisplayName(nextStatus),
                IsAllowed = isAllowed
            });
        }

        return transitions;
    }

    public async Task<OperationResult> UpdateItemConditionsAsync(int returnHeaderId, byte[] rowVersion, IReadOnlyList<UpdateReturnItemConditionDto> items)
    {
        if (!CanReviewReturns())
        {
            return OperationResult.Failure("Kosullar guncellenemedi.", "Bu islem icin yetkiniz bulunmuyor.");
        }

        if (items.Count == 0)
        {
            return OperationResult.Failure("Kosullar guncellenemedi.", "Guncellenecek iade kalemi bulunamadi.");
        }

        if (items.Any(x => x.ReturnItemId <= 0))
        {
            return OperationResult.Failure("Kosullar guncellenemedi.", "Gecersiz iade kalemi algilandi.");
        }

        if (items.GroupBy(x => x.ReturnItemId).Any(x => x.Count() > 1))
        {
            return OperationResult.Failure("Kosullar guncellenemedi.", "Ayni iade kalemi birden fazla kez gonderilemez.");
        }

        if (items.Any(x => !IsValidCondition(x.ProductCondition)))
        {
            return OperationResult.Failure("Kosullar guncellenemedi.", "Tum iade kalemleri icin gecerli bir urun durumu secmelisiniz.");
        }

        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        try
        {
            var header = await _context.ReturnHeaders
                .Include(x => x.Items)
                .FirstOrDefaultAsync(x => x.Id == returnHeaderId);

            if (header is null)
            {
                await transaction.RollbackAsync();
                return OperationResult.Failure("Kosullar guncellenemedi.", "Iade kaydi bulunamadi.");
            }

            var currentStatus = ReturnStatusWorkflow.Normalize(header.Status);
            if (currentStatus is not ReturnStatus.Pending and not ReturnStatus.Approved)
            {
                await transaction.RollbackAsync();
                return OperationResult.Failure("Kosullar guncellenemedi.", "Urun durumlari sadece beklemede veya onayli iadelerde guncellenebilir.");
            }

            if (rowVersion is { Length: > 0 })
            {
                _context.Entry(header).Property(x => x.RowVersion).OriginalValue = rowVersion;
            }
            var itemMap = header.Items.ToDictionary(x => x.Id);
            foreach (var item in items)
            {
                if (!itemMap.TryGetValue(item.ReturnItemId, out var returnItem))
                {
                    await transaction.RollbackAsync();
                    return OperationResult.Failure("Kosullar guncellenemedi.", "Secilen iade kalemlerinden biri bu iade kaydina ait degil.");
                }

                returnItem.ProductCondition = item.ProductCondition;
                returnItem.UpdatedDate = DateTime.UtcNow;
            }

            header.UpdatedDate = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            return OperationResult.Success("Iade kalemi kosullari guncellendi.");
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync();
            _context.ChangeTracker.Clear();
            return OperationResult.Failure(
                "Kosullar guncellenemedi.",
                "Bu kayit baska bir kullanici tarafindan guncellendi. Sayfayi yenileyip tekrar deneyin.");
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync();
            return OperationResult.Failure("Kosullar guncellenemedi.", "Iade kalemi kosullari kaydedilemedi.");
        }
    }

    public async Task<OperationResult> ChangeStatusAsync(ChangeReturnStatusDto dto)
    {
        if (dto.ReturnHeaderId <= 0)
        {
            return OperationResult.Failure("Durum guncellenemedi.", "Gecersiz iade kaydi.");
        }

        var targetStatus = ReturnStatusWorkflow.Normalize(dto.NewStatus);
        if (targetStatus is ReturnStatus.Approved or ReturnStatus.Rejected)
        {
            if (!CanReviewReturns())
            {
                return OperationResult.Failure("Durum guncellenemedi.", "Bu islem icin yetkiniz bulunmuyor.");
            }
        }
        else if (targetStatus is ReturnStatus.AddedToStock or ReturnStatus.Scrapped)
        {
            if (!CanHandleWarehouseReturnActions())
            {
                return OperationResult.Failure("Durum guncellenemedi.", "Bu islem icin yetkiniz bulunmuyor.");
            }
        }

        var ownsTransaction = _context.Database.CurrentTransaction is null;
        await using var transaction = ownsTransaction
            ? await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable)
            : null;

        try
        {
            var header = await _context.ReturnHeaders
                .Include(x => x.Order)
                .Include(x => x.Items)
                .FirstOrDefaultAsync(x => x.Id == dto.ReturnHeaderId);

            if (header is null)
            {
                if (transaction is not null)
                {
                    await transaction.RollbackAsync();
                }

                return OperationResult.Failure("Durum guncellenemedi.", "Iade kaydi bulunamadi.");
            }

            var currentStatus = ReturnStatusWorkflow.Normalize(header.Status);
            if (!ReturnStatusWorkflow.IsTransitionAllowed(currentStatus, targetStatus))
            {
                if (transaction is not null)
                {
                    await transaction.RollbackAsync();
                }

                return OperationResult.Failure("Durum guncellenemedi.", InvalidTransitionMessage);
            }

            if (targetStatus == ReturnStatus.Approved)
            {
                if (header.Items.Count == 0)
                {
                    if (transaction is not null)
                    {
                        await transaction.RollbackAsync();
                    }

                    return OperationResult.Failure("Durum guncellenemedi.", "Onay icin iade kalemleri bulunmuyor.");
                }

                if (header.Items.Any(x => !IsValidCondition(x.ProductCondition)))
                {
                    if (transaction is not null)
                    {
                        await transaction.RollbackAsync();
                    }

                    return OperationResult.Failure("Durum guncellenemedi.", "Iadeyi onaylamadan once tum urun durumlarini secmelisiniz.");
                }
            }

            if (targetStatus == ReturnStatus.AddedToStock)
            {
                if (header.Items.Count == 0)
                {
                    if (transaction is not null)
                    {
                        await transaction.RollbackAsync();
                    }

                    return OperationResult.Failure("Durum guncellenemedi.", "Stoga alinacak iade kalemi bulunmuyor.");
                }

                if (header.Items.Any(x => !IsValidCondition(x.ProductCondition)))
                {
                    if (transaction is not null)
                    {
                        await transaction.RollbackAsync();
                    }

                    return OperationResult.Failure("Durum guncellenemedi.", "Tum iade kalemleri icin gecerli bir urun durumu secilmelidir.");
                }

                if (header.Items.Any(x => x.ProductCondition is ProductCondition.Damaged or ProductCondition.MissingPart or ProductCondition.Unusable))
                {
                    if (transaction is not null)
                    {
                        await transaction.RollbackAsync();
                    }

                    return OperationResult.Failure("Durum guncellenemedi.", "Hasarli veya eksik urunler stoga geri alinamaz.");
                }

                foreach (var item in header.Items.OrderBy(x => x.Id))
                {
                    var warehouseId = await ResolveReturnWarehouseIdAsync(header.Order.OrderNumber, item.ProductId);
                    if (!warehouseId.HasValue)
                    {
                        if (transaction is not null)
                        {
                            await transaction.RollbackAsync();
                        }

                        return OperationResult.Failure("Durum guncellenemedi.", "Iade stok girisi icin uygun depo belirlenemedi.");
                    }

                    var movementResult = await _stockMovementService.CreateReturnReceiptAsync(
                        item.ProductId,
                        warehouseId.Value,
                        item.Quantity,
                        header.ReturnNo,
                        DateTime.UtcNow);

                    if (!movementResult.Succeeded)
                    {
                        if (transaction is not null)
                        {
                            await transaction.RollbackAsync();
                        }

                        var errors = movementResult.Errors.Count > 0 ? movementResult.Errors : [movementResult.Message];
                        return OperationResult.Failure("Durum guncellenemedi.", errors);
                    }
                }
            }

            var oldValues = new
            {
                Status = ReturnStatusWorkflow.GetDisplayName(currentStatus),
                header.Description
            };

            if (dto.RowVersion is { Length: > 0 })
            {
                _context.Entry(header).Property(x => x.RowVersion).OriginalValue = dto.RowVersion;
            }
            header.Status = targetStatus;
            header.UpdatedDate = DateTime.UtcNow;
            header.Description = MergeStatusNote(header.Description, dto.Note);

            if (_statusHistoryService is not null)
            {
                await _statusHistoryService.RecordReturnStatusChangeAsync(
                    header.Id,
                    currentStatus,
                    targetStatus,
                    dto.Note);
            }

            await _context.SaveChangesAsync();
            await _auditService.WriteAsync(new AuditWriteDto
            {
                EntityName = AuditEntities.Return,
                EntityId = header.Id,
                Action = AuditActions.StatusChange,
                OldValues = oldValues,
                NewValues = new
                {
                    Status = ReturnStatusWorkflow.GetDisplayName(header.Status),
                    header.Description
                },
                AdditionalData = new
                {
                    header.ReturnNo,
                    header.OrderId,
                    PreviousStatus = ReturnStatusWorkflow.GetDisplayName(currentStatus),
                    NewStatus = ReturnStatusWorkflow.GetDisplayName(targetStatus),
                    ReturnHeaderId = header.Id
                }
            });

            if (targetStatus == ReturnStatus.AddedToStock || targetStatus == ReturnStatus.Scrapped)
            {
                await _auditService.WriteAsync(new AuditWriteDto
                {
                    EntityName = AuditEntities.Return,
                    EntityId = header.Id,
                    Action = targetStatus == ReturnStatus.AddedToStock ? AuditActions.AddedToStock : AuditActions.Scrapped,
                    AdditionalData = new
                    {
                        header.ReturnNo,
                        header.OrderId,
                        ItemCount = header.Items.Count,
                        TotalQuantity = header.Items.Sum(x => x.Quantity),
                        ReturnHeaderId = header.Id
                    }
                });
            }

            if (targetStatus is ReturnStatus.Approved or ReturnStatus.Rejected or ReturnStatus.AddedToStock or ReturnStatus.Scrapped)
            {
                var recipientRoles = targetStatus switch
                {
                    ReturnStatus.Approved => new[] { RoleConstants.Warehouse, RoleConstants.Manager },
                    ReturnStatus.Rejected => new[] { RoleConstants.Sales, RoleConstants.Manager },
                    ReturnStatus.AddedToStock or ReturnStatus.Scrapped => new[] { RoleConstants.Sales, RoleConstants.Manager, RoleConstants.Warehouse },
                    _ => Array.Empty<string>()
                };

                await _notificationService.CreateAsync(new CreateNotificationDto
                {
                    Type = targetStatus switch
                    {
                        ReturnStatus.Approved => NotificationType.ReturnApproved,
                        ReturnStatus.Rejected => NotificationType.ReturnRejected,
                        _ => NotificationType.ReturnApproved
                    },
                    Priority = NotificationPriority.Normal,
                    Channel = NotificationChannel.InApp,
                    Title = $"Iade durumu guncellendi: {header.ReturnNo}",
                    Message = $"Iade durumu {ReturnStatusWorkflow.GetDisplayName(targetStatus)} olarak guncellendi.",
                    EntityType = AuditEntities.Return,
                    EntityId = header.Id,
                    RecipientUserIds = header.CreatedByUserId.HasValue ? [header.CreatedByUserId.Value] : [],
                    RecipientRoles = recipientRoles,
                    CreatedByUserId = GetCurrentUserId(),
                    CreatedBy = GetCurrentUserName(),
                    DeepLink = $"/Returns/Detail/{header.Id}"
                });
            }

            await _workflowService.RecordActionAsync(new ApprovalActionCommandDto
            {
                EntityName = AuditEntities.Return,
                EntityId = header.Id,
                Decision = targetStatus switch
                {
                    ReturnStatus.Rejected => ApprovalDecision.Reject,
                    ReturnStatus.AddedToStock or ReturnStatus.Scrapped => ApprovalDecision.Complete,
                    _ => ApprovalDecision.Approve
                },
                ToStepKey = targetStatus switch
                {
                    ReturnStatus.Approved => "ManagerApproval",
                    ReturnStatus.Rejected => "Rejected",
                    ReturnStatus.AddedToStock or ReturnStatus.Scrapped => "Completed",
                    _ => targetStatus.ToString()
                },
                Note = dto.Note
            });

            if (transaction is not null)
            {
                await transaction.CommitAsync();
            }

            await PublishStatusUpdateAsync(header, currentStatus, targetStatus);
            if (_cacheInvalidationService is not null)
            {
                await _cacheInvalidationService.InvalidateReturnsAsync(CancellationToken.None);
                await _cacheInvalidationService.InvalidateInventoryAsync(CancellationToken.None);
                await _cacheInvalidationService.InvalidateDashboardAsync(CancellationToken.None);
                await _cacheInvalidationService.InvalidateReportsAsync(CancellationToken.None);
                await _cacheInvalidationService.InvalidateForecastsAsync(CancellationToken.None);
            }

            return OperationResult.Success(targetStatus switch
            {
                ReturnStatus.Approved => "Iade onaylandi.",
                ReturnStatus.Rejected => "Iade reddedildi.",
                ReturnStatus.AddedToStock => "Iade urunleri stoga geri alindi.",
                ReturnStatus.Scrapped => "Iade hurdaya ayrildi.",
                _ => "Iade durumu guncellendi."
            });
        }
        catch (DbUpdateConcurrencyException)
        {
            if (transaction is not null)
            {
                await transaction.RollbackAsync();
            }

            _context.ChangeTracker.Clear();
            return OperationResult.Failure(
                "Durum guncellenemedi.",
                "Bu kayit baska bir kullanici tarafindan guncellendi. Sayfayi yenileyip tekrar deneyin.");
        }
        catch (DbUpdateException)
        {
            if (transaction is not null)
            {
                await transaction.RollbackAsync();
            }

            return OperationResult.Failure("Durum guncellenemedi.", "Iade durumu veritabanina kaydedilemedi.");
        }
        catch
        {
            if (transaction is not null)
            {
                await transaction.RollbackAsync();
            }

            throw;
        }
    }

    private async Task<ReturnReason> GetOrCreateCanonicalReturnReasonAsync()
    {
        var matchingReasons = await _context.ReturnReasons
            .Where(x => EF.Functions.Collate(x.Name.Trim(), "Latin1_General_100_CI_AI") == "Genel Iade")
            .OrderBy(x => x.Id)
            .ToListAsync();

        if (matchingReasons.Count > 0)
        {
            var canonicalReason = matchingReasons[0];
            if (!canonicalReason.IsActive)
            {
                canonicalReason.IsActive = true;
                canonicalReason.UpdatedDate = DateTime.UtcNow;
                await _context.SaveChangesAsync();
            }

            return canonicalReason;
        }

        var defaultReason = new ReturnReason
        {
            Name = "Genel Iade",
            Description = "Sprint 8 varsayilan iade nedeni",
            IsActive = true,
            CreatedDate = DateTime.UtcNow
        };

        _context.ReturnReasons.Add(defaultReason);
        await _context.SaveChangesAsync();
        return defaultReason;
    }

    private async Task<string> GenerateReturnNoAsync(int year)
    {
        var prefix = $"RT-{year}-";
        var lastReturnNo = await _context.ReturnHeaders
            .AsNoTracking()
            .Where(x => x.ReturnNo.StartsWith(prefix))
            .OrderByDescending(x => x.ReturnNo)
            .Select(x => x.ReturnNo)
            .FirstOrDefaultAsync();

        var nextSequence = 1;
        if (!string.IsNullOrWhiteSpace(lastReturnNo))
        {
            var sequencePart = lastReturnNo[prefix.Length..];
            if (int.TryParse(sequencePart, out var parsedSequence))
            {
                nextSequence = parsedSequence + 1;
            }
        }

        return $"{prefix}{nextSequence:000000}";
    }

    private async Task<int?> ResolveReturnWarehouseIdAsync(string orderNo, int productId)
    {
        var warehouseFromShipment = await _context.StockMovements
            .AsNoTracking()
            .Include(x => x.Warehouse)
            .Where(x =>
                x.ProductId == productId &&
                x.MovementType == StockMovementType.Out &&
                x.ReferenceNo == orderNo &&
                x.Warehouse.IsActive)
            .OrderByDescending(x => x.MovementDate)
            .ThenByDescending(x => x.Id)
            .Select(x => (int?)x.WarehouseId)
            .FirstOrDefaultAsync();

        if (warehouseFromShipment.HasValue)
        {
            return warehouseFromShipment.Value;
        }

        return await _context.Stocks
            .AsNoTracking()
            .Include(x => x.Warehouse)
            .Where(x => x.ProductId == productId && x.Warehouse.IsActive)
            .OrderByDescending(x => x.Quantity)
            .ThenBy(x => x.WarehouseId)
            .Select(x => (int?)x.WarehouseId)
            .FirstOrDefaultAsync();
    }

    private bool CanReviewReturns()
    {
        var user = _httpContextAccessor.HttpContext?.User;
        return user?.Identity?.IsAuthenticated == true &&
               (user.IsInRole(RoleConstants.Admin) ||
                user.IsInRole(RoleConstants.Manager) ||
                user.IsInRole(RoleConstants.Sales));
    }

    private bool CanHandleWarehouseReturnActions()
    {
        var user = _httpContextAccessor.HttpContext?.User;
        return user?.Identity?.IsAuthenticated == true &&
               (user.IsInRole(RoleConstants.Admin) ||
                user.IsInRole(RoleConstants.Manager) ||
                user.IsInRole(RoleConstants.Warehouse));
    }

    private static bool IsValidCondition(ProductCondition condition)
    {
        return condition is ProductCondition.New
            or ProductCondition.OpenBox
            or ProductCondition.Damaged
            or ProductCondition.MissingPart
            or ProductCondition.Unusable;
    }

    private static ProductCondition NormalizeProductCondition(ProductCondition condition)
    {
        return IsValidCondition(condition) ? condition : ProductCondition.OpenBox;
    }

    private static string GetProductConditionDisplayName(ProductCondition condition)
    {
        return NormalizeProductCondition(condition) switch
        {
            ProductCondition.New => "Yeni",
            ProductCondition.OpenBox => "Acik Kutu",
            ProductCondition.Damaged => "Hasarli",
            ProductCondition.MissingPart => "Eksik Parca",
            ProductCondition.Unusable => "Kullanilamaz",
            _ => condition.ToString()
        };
    }

    private int? GetCurrentUserId()
    {
        var userIdValue = _httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(userIdValue, out var parsedUserId) ? parsedUserId : null;
    }

    private string GetCurrentUserName()
    {
        var user = _httpContextAccessor.HttpContext?.User;
        return user?.Identity?.Name ?? "System";
    }

    private static string? MergeStatusNote(string? currentDescription, string? note)
    {
        var trimmedNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (trimmedNote is null)
        {
            return currentDescription;
        }

        var noteLine = $"Durum Notu: {trimmedNote}";
        if (string.IsNullOrWhiteSpace(currentDescription))
        {
            return noteLine;
        }

        return currentDescription.Contains(noteLine, StringComparison.Ordinal)
            ? currentDescription
            : $"{currentDescription}{Environment.NewLine}{noteLine}";
    }

    private async Task PublishCreateUpdateAsync(ReturnHeader header)
    {
        try
        {
            await _dashboardBroadcaster.BroadcastAsync(new DashboardLiveUpdateDto
            {
                EventType = "return-created",
                KpiDeltas =
                [
                    new DashboardKpiDeltaDto { Key = "pending-returns", Delta = 1 }
                ],
                Activities =
                [
                    new AuditActivityDto
                    {
                        EntityName = AuditEntities.Return,
                        EntityId = header.Id,
                        Action = AuditActions.Create,
                        UserName = GetCurrentUserName(),
                        Role = _httpContextAccessor.HttpContext?.User?.FindFirstValue(ClaimTypes.Role) ?? "System",
                        TimestampUtc = DateTime.UtcNow,
                        Success = true,
                        Icon = "bi bi-arrow-counterclockwise",
                        Title = "Yeni iade olusturuldu",
                        Description = $"{header.ReturnNo} iade kaydi olusturuldu.",
                        DetailUrl = $"/Returns/Detail/{header.Id}"
                    }
                ]
            });
        }
        catch
        {
        }
    }

    private async Task PublishStatusUpdateAsync(ReturnHeader header, ReturnStatus previousStatus, ReturnStatus targetStatus)
    {
        try
        {
            var pendingDelta = 0;
            if ((previousStatus is ReturnStatus.Pending or ReturnStatus.Approved) &&
                targetStatus is ReturnStatus.Rejected or ReturnStatus.AddedToStock or ReturnStatus.Scrapped)
            {
                pendingDelta = -1;
            }
            else if (previousStatus == ReturnStatus.Pending && targetStatus == ReturnStatus.Approved)
            {
                pendingDelta = 0;
            }

            var chartDeltas = new List<DashboardChartDeltaDto>();
            if (targetStatus == ReturnStatus.Approved)
            {
                chartDeltas.Add(new DashboardChartDeltaDto
                {
                    ChartKey = "workflowStatusDistribution",
                    Label = "Bekleyen",
                    SeriesDeltas = [ new DashboardChartSeriesDeltaDto { SeriesLabel = "Workflow", Delta = -1 } ]
                });
                chartDeltas.Add(new DashboardChartDeltaDto
                {
                    ChartKey = "workflowStatusDistribution",
                    Label = "Onaylanan",
                    SeriesDeltas = [ new DashboardChartSeriesDeltaDto { SeriesLabel = "Workflow", Delta = 1 } ]
                });
            }
            else if (targetStatus == ReturnStatus.Rejected)
            {
                chartDeltas.Add(new DashboardChartDeltaDto
                {
                    ChartKey = "workflowStatusDistribution",
                    Label = "Bekleyen",
                    SeriesDeltas = [ new DashboardChartSeriesDeltaDto { SeriesLabel = "Workflow", Delta = -1 } ]
                });
                chartDeltas.Add(new DashboardChartDeltaDto
                {
                    ChartKey = "workflowStatusDistribution",
                    Label = "Reddedilen",
                    SeriesDeltas = [ new DashboardChartSeriesDeltaDto { SeriesLabel = "Workflow", Delta = 1 } ]
                });
            }
            else if (targetStatus is ReturnStatus.AddedToStock or ReturnStatus.Scrapped)
            {
                chartDeltas.Add(new DashboardChartDeltaDto
                {
                    ChartKey = "workflowStatusDistribution",
                    Label = "Onaylanan",
                    SeriesDeltas = [ new DashboardChartSeriesDeltaDto { SeriesLabel = "Workflow", Delta = -1 } ]
                });
            }

            await _dashboardBroadcaster.BroadcastAsync(new DashboardLiveUpdateDto
            {
                EventType = "return-status-changed",
                KpiDeltas =
                [
                    new DashboardKpiDeltaDto { Key = "pending-returns", Delta = pendingDelta }
                ],
                ChartDeltas = chartDeltas,
                Activities =
                [
                    new AuditActivityDto
                    {
                        EntityName = AuditEntities.Return,
                        EntityId = header.Id,
                        Action = targetStatus switch
                        {
                            ReturnStatus.Approved => AuditActions.Approve,
                            ReturnStatus.Rejected => AuditActions.Reject,
                            ReturnStatus.AddedToStock or ReturnStatus.Scrapped => AuditActions.StockApplied,
                            _ => AuditActions.StatusChange
                        },
                        UserName = GetCurrentUserName(),
                        Role = _httpContextAccessor.HttpContext?.User?.FindFirstValue(ClaimTypes.Role) ?? "System",
                        TimestampUtc = DateTime.UtcNow,
                        Success = true,
                        Icon = "bi bi-arrow-counterclockwise",
                        Title = "Iade durumu guncellendi",
                        Description = $"{header.ReturnNo} iadesi {ReturnStatusWorkflow.GetDisplayName(targetStatus)} durumuna alindi.",
                        DetailUrl = $"/Returns/Detail/{header.Id}"
                    }
                ]
            });
        }
        catch
        {
        }
    }

    private static bool IsRetryableCreateException(Exception exception)
    {
        return FindSqlException(exception) is { Number: 1205 };
    }

    private static SqlException? FindSqlException(Exception? exception)
    {
        while (exception is not null)
        {
            if (exception is SqlException sqlException)
            {
                return sqlException;
            }

            exception = exception.InnerException;
        }

        return null;
    }

    private static object BuildReturnSnapshot(ReturnHeader header)
    {
        return new
        {
            header.ReturnNo,
            header.OrderId,
            Status = ReturnStatusWorkflow.GetDisplayName(header.Status),
            header.Description,
            ItemCount = header.Items?.Count ?? 0,
            TotalQuantity = header.Items?.Sum(x => x.Quantity) ?? 0,
            header.UpdatedDate
        };
    }
}
