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
using StockPilot.Application.PurchaseOrders;
using StockPilot.Application.PurchaseOrders.Dtos;
using StockPilot.Application.PurchaseOrders.Services;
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

namespace StockPilot.Infrastructure.Services.PurchaseOrders;

public class PurchaseOrderService : IPurchaseOrderService
{
    private const string InvalidTransitionMessage = "Bu satin alma siparisi icin secilen durum gecisine izin verilmiyor.";
    private const decimal MaxUnitPrice = 9999999999999999.99m;
    private readonly AppDbContext _context;
    private readonly IAuditService _auditService;
    private readonly INotificationService _notificationService;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IDashboardBroadcaster _dashboardBroadcaster;
    private readonly IStockMovementService _stockMovementService;
    private readonly ICacheInvalidationService? _cacheInvalidationService;
    private readonly IStatusHistoryService? _statusHistoryService;
    private readonly IWorkflowService _workflowService;
    private sealed class StatusCountRow
    {
        public PurchaseOrderStatus Status { get; set; }
        public int Count { get; set; }
    }

    public PurchaseOrderService(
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
        _cacheInvalidationService = cacheInvalidationService;
        _statusHistoryService = statusHistoryService;
        _workflowService = workflowService;
    }

    public PurchaseOrderService(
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

    public PurchaseOrderService(
        AppDbContext context,
        IHttpContextAccessor httpContextAccessor,
        IStockMovementService stockMovementService,
        IAuditService auditService,
        IDashboardBroadcaster dashboardBroadcaster,
        IWorkflowService workflowService)
        : this(context, httpContextAccessor, stockMovementService, auditService, NullNotificationService.Instance, dashboardBroadcaster, workflowService, null)
    {
    }

    public PurchaseOrderService(
        AppDbContext context,
        IHttpContextAccessor httpContextAccessor,
        IStockMovementService stockMovementService,
        IAuditService auditService,
        IWorkflowService workflowService)
        : this(context, httpContextAccessor, stockMovementService, auditService, NullNotificationService.Instance, NullDashboardBroadcaster.Instance, workflowService, null)
    {
    }

    public async Task<PagedResult<PurchaseOrderListDto>> GetPagedAsync(PurchaseOrderFilterDto filter)
    {
        var page = filter.Page <= 0 ? 1 : filter.Page;
        var pageSize = filter.PageSize <= 0 ? 20 : filter.PageSize;

        var query = _context.PurchaseOrders
            .AsNoTracking()
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var searchTerm = filter.SearchTerm.Trim();
            query = query.Where(x =>
                x.PurchaseOrderNumber.Contains(searchTerm) ||
                x.Supplier.CompanyName.Contains(searchTerm) ||
                x.Warehouse.Name.Contains(searchTerm) ||
                x.Items.Any(i => i.Product.SKU.Contains(searchTerm) || i.Product.Name.Contains(searchTerm)));
        }

        if (filter.SupplierId.HasValue)
        {
            query = query.Where(x => x.SupplierId == filter.SupplierId.Value);
        }

        if (filter.WarehouseId.HasValue)
        {
            query = query.Where(x => x.WarehouseId == filter.WarehouseId.Value);
        }

        if (filter.Status.HasValue)
        {
            query = query.Where(x => x.Status == filter.Status.Value);
        }

        if (filter.DateFrom.HasValue)
        {
            var fromDate = filter.DateFrom.Value.Date;
            query = query.Where(x => x.OrderDate >= fromDate);
        }

        if (filter.DateTo.HasValue)
        {
            var toDateExclusive = filter.DateTo.Value.Date.AddDays(1);
            query = query.Where(x => x.OrderDate < toDateExclusive);
        }

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderByDescending(x => x.OrderDate)
            .ThenByDescending(x => x.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new PurchaseOrderListDto
            {
                Id = x.Id,
                PurchaseOrderNumber = x.PurchaseOrderNumber,
                SupplierName = x.Supplier.CompanyName,
                WarehouseName = x.Warehouse.Name,
                Status = x.Status.ToString(),
                ItemCount = x.Items.Count,
                TotalQuantity = x.Items.Sum(i => i.Quantity),
                TotalAmount = x.TotalAmount,
                OrderDate = x.OrderDate,
                ExpectedDeliveryDate = x.ExpectedDeliveryDate,
                CreatedDate = x.CreatedDate
            })
            .ToListAsync();

        return new PagedResult<PurchaseOrderListDto>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = totalCount == 0 ? 1 : (int)Math.Ceiling(totalCount / (double)pageSize)
        };
    }

    public async Task<PurchaseOrderDashboardDto> GetDashboardMetricsAsync()
    {
        var now = DateTime.UtcNow;
        var monthStart = new DateTime(now.Year, now.Month, 1);
        var nextMonthStart = monthStart.AddMonths(1);

        var baseQuery = _context.PurchaseOrders.AsNoTracking();

        var statusCounts = await baseQuery
            .GroupBy(x => x.Status)
            .Select(x => new StatusCountRow
            {
                Status = x.Key,
                Count = x.Count()
            })
            .ToListAsync();

        var totalPurchaseOrders = statusCounts.Sum(x => x.Count);
        var totalPurchaseAmount = await baseQuery.SumAsync(x => (decimal?)x.TotalAmount) ?? 0m;
        var thisMonthPurchaseAmount = await baseQuery
            .Where(x => x.OrderDate >= monthStart && x.OrderDate < nextMonthStart)
            .SumAsync(x => (decimal?)x.TotalAmount) ?? 0m;
        var pendingDeliveryAmount = await baseQuery
            .Where(x => x.Status == PurchaseOrderStatus.Approved || x.Status == PurchaseOrderStatus.Ordered)
            .SumAsync(x => (decimal?)x.TotalAmount) ?? 0m;

        var topSuppliers = await baseQuery
            .GroupBy(x => new { x.SupplierId, x.Supplier.CompanyName })
            .Select(x => new PurchaseOrderTopSupplierDto
            {
                SupplierId = x.Key.SupplierId,
                SupplierName = x.Key.CompanyName,
                OrderCount = x.Count(),
                TotalAmount = x.Sum(y => y.TotalAmount)
            })
            .OrderByDescending(x => x.TotalAmount)
            .ThenBy(x => x.SupplierName)
            .Take(5)
            .ToListAsync();

        var recentOrders = await baseQuery
            .OrderByDescending(x => x.CreatedDate)
            .ThenByDescending(x => x.Id)
            .Take(5)
            .Select(x => new PurchaseOrderRecentDto
            {
                Id = x.Id,
                PurchaseOrderNumber = x.PurchaseOrderNumber,
                SupplierName = x.Supplier.CompanyName,
                WarehouseName = x.Warehouse.Name,
                Status = x.Status.ToString(),
                TotalAmount = x.TotalAmount,
                CreatedDate = x.CreatedDate
            })
            .ToListAsync();

        return new PurchaseOrderDashboardDto
        {
            TotalPurchaseOrders = totalPurchaseOrders,
            DraftCount = GetStatusCount(statusCounts, PurchaseOrderStatus.Draft),
            ApprovedCount = GetStatusCount(statusCounts, PurchaseOrderStatus.Approved),
            OrderedCount = GetStatusCount(statusCounts, PurchaseOrderStatus.Ordered),
            ReceivedCount = GetStatusCount(statusCounts, PurchaseOrderStatus.Received),
            CompletedCount = GetStatusCount(statusCounts, PurchaseOrderStatus.Completed),
            CancelledCount = GetStatusCount(statusCounts, PurchaseOrderStatus.Cancelled),
            TotalPurchaseAmount = totalPurchaseAmount,
            ThisMonthPurchaseAmount = thisMonthPurchaseAmount,
            PendingDeliveryAmount = pendingDeliveryAmount,
            TopSuppliersByAmount = topSuppliers,
            RecentPurchaseOrders = recentOrders,
            OrdersByStatus = BuildStatusSummary(statusCounts)
        };
    }

    public async Task<OperationResult> CreateAsync(CreatePurchaseOrderDto dto)
    {
        dto.Items ??= [];
        var validItems = dto.Items
            .Where(x => x.ProductId > 0 || x.Quantity > 0 || x.UnitPrice > 0)
            .ToList();

        var validationError = ValidateDraftPayload(dto.SupplierId, dto.WarehouseId, dto.OrderDate, dto.ExpectedDeliveryDate, validItems);
        if (validationError is not null)
        {
            return validationError;
        }

        if (validItems.GroupBy(x => x.ProductId).Any(x => x.Count() > 1))
        {
            return OperationResult.Failure("Satin alma siparisi olusturulamadi.", "Ayni urun satin alma siparisinde birden fazla kez eklenemez.");
        }

        var lookupValidationResult = await ValidateLookupReferencesAsync(
            dto.SupplierId,
            dto.WarehouseId,
            validItems.Select(x => x.ProductId).Distinct().ToList());

        if (!lookupValidationResult.Succeeded)
        {
            return lookupValidationResult;
        }

        var lineItems = await BuildLineItemsAsync(validItems);
        var now = DateTime.UtcNow;
        var currentUserId = GetCurrentUserId();

        for (var attempt = 0; attempt < 10; attempt++)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);

            try
            {
                var purchaseOrderNumber = await GeneratePurchaseOrderNumberAsync(now.Year);
                var purchaseOrder = new PurchaseOrder
                {
                    PurchaseOrderNumber = purchaseOrderNumber,
                    SupplierId = dto.SupplierId,
                    WarehouseId = dto.WarehouseId,
                    Status = PurchaseOrderStatus.Draft,
                    OrderDate = dto.OrderDate,
                    ExpectedDeliveryDate = dto.ExpectedDeliveryDate,
                    Notes = NormalizeNote(dto.Notes),
                    TotalAmount = lineItems.Sum(x => x.LineTotal),
                    CreatedByUserId = currentUserId,
                    CreatedDate = now,
                    Items = lineItems.Select(x => new PurchaseOrderItem
                    {
                        ProductId = x.ProductId,
                        Quantity = x.Quantity,
                        UnitPrice = x.UnitPrice,
                        LineTotal = x.LineTotal,
                        CreatedDate = now
                    }).ToList()
                };

                _context.PurchaseOrders.Add(purchaseOrder);
                await _context.SaveChangesAsync();
                await _auditService.WriteAsync(new AuditWriteDto
                {
                    EntityName = AuditEntities.PurchaseOrder,
                    EntityId = purchaseOrder.Id,
                    Action = AuditActions.Create,
                    NewValues = BuildPurchaseOrderSnapshot(purchaseOrder),
                    AdditionalData = BuildPurchaseOrderMetadata(purchaseOrder)
                });
                await _workflowService.EnsureInstanceAsync(new WorkflowInstanceCommandDto
                {
                    EntityName = AuditEntities.PurchaseOrder,
                    EntityId = purchaseOrder.Id,
                    EntityDisplayName = purchaseOrder.PurchaseOrderNumber,
                    WorkflowName = "Purchase Order Approval",
                    InitialStepKey = "Draft",
                    Priority = purchaseOrder.TotalAmount > 100000 ? "High" : "Normal"
                });
                await _notificationService.CreateAsync(new CreateNotificationDto
                {
                    Type = NotificationType.PurchaseCreated,
                    Priority = NotificationPriority.High,
                    Channel = NotificationChannel.InApp,
                    Title = $"Yeni satin alma siparisi: {purchaseOrder.PurchaseOrderNumber}",
                    Message = $"{purchaseOrder.PurchaseOrderNumber} onay bekliyor.",
                    EntityType = AuditEntities.PurchaseOrder,
                    EntityId = purchaseOrder.Id,
                    RecipientRoles = [RoleConstants.Admin, RoleConstants.Manager],
                    CreatedByUserId = currentUserId,
                    CreatedBy = GetCurrentUserName(),
                    DeepLink = $"/PurchaseOrders/Detail/{purchaseOrder.Id}"
                });
                await transaction.CommitAsync();
                if (_cacheInvalidationService is not null)
                {
                    await _cacheInvalidationService.InvalidatePurchaseOrdersAsync();
                    await _cacheInvalidationService.InvalidateInventoryAsync();
                    await _cacheInvalidationService.InvalidateDashboardAsync();
                    await _cacheInvalidationService.InvalidateReportsAsync();
                    await _cacheInvalidationService.InvalidateForecastsAsync();
                }

                return OperationResult.Success($"Satin alma siparisi {purchaseOrderNumber} basariyla olusturuldu.");
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                _context.ChangeTracker.Clear();

                if (!IsRetryablePurchaseCreationException(ex))
                {
                    throw;
                }

                if (attempt == 9)
                {
                    return OperationResult.Failure("Satin alma siparisi olusturulamadi.", "Satin alma numarasi olusturulurken bir cakisma olustu.");
                }

                await Task.Delay(25 * (attempt + 1));
            }
        }

        return OperationResult.Failure("Satin alma siparisi olusturulamadi.", "Satin alma numarasi olusturulamadi.");
    }

    public async Task<UpdatePurchaseOrderDto?> GetForUpdateAsync(int id)
    {
        var purchaseOrder = await _context.PurchaseOrders
            .AsNoTracking()
            .Include(x => x.Items)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (purchaseOrder is null || !PurchaseOrderStatusWorkflow.CanEdit(purchaseOrder.Status))
        {
            return null;
        }

        return new UpdatePurchaseOrderDto
        {
            Id = purchaseOrder.Id,
            RowVersion = purchaseOrder.RowVersion,
            SupplierId = purchaseOrder.SupplierId,
            WarehouseId = purchaseOrder.WarehouseId,
            OrderDate = purchaseOrder.OrderDate,
            ExpectedDeliveryDate = purchaseOrder.ExpectedDeliveryDate,
            Notes = purchaseOrder.Notes,
            Items = purchaseOrder.Items
                .OrderBy(x => x.Id)
                .Select(x => new UpdatePurchaseOrderItemDto
                {
                    Id = x.Id,
                    ProductId = x.ProductId,
                    Quantity = x.Quantity,
                    UnitPrice = x.UnitPrice
                })
                .ToList()
        };
    }

    public async Task<OperationResult> UpdateAsync(UpdatePurchaseOrderDto dto)
    {
        dto.Items ??= [];
        var validItems = dto.Items
            .Where(x => x.ProductId > 0 || x.Quantity > 0 || x.UnitPrice > 0 || x.Id.HasValue)
            .ToList();

        var validationError = ValidateDraftPayload(dto.SupplierId, dto.WarehouseId, dto.OrderDate, dto.ExpectedDeliveryDate, validItems);
        if (validationError is not null)
        {
            return validationError;
        }

        if (validItems.GroupBy(x => x.ProductId).Any(x => x.Count() > 1))
        {
            return OperationResult.Failure("Satin alma siparisi guncellenemedi.", "Ayni urun satin alma siparisinde birden fazla kez eklenemez.");
        }

        var lookupValidationResult = await ValidateLookupReferencesAsync(
            dto.SupplierId,
            dto.WarehouseId,
            validItems.Select(x => x.ProductId).Distinct().ToList());

        if (!lookupValidationResult.Succeeded)
        {
            return lookupValidationResult;
        }

        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);

        try
        {
            var purchaseOrder = await _context.PurchaseOrders
                .Include(x => x.Items)
                .FirstOrDefaultAsync(x => x.Id == dto.Id);

            if (purchaseOrder is null)
            {
                return OperationResult.Failure("Satin alma siparisi guncellenemedi.", "Satin alma siparisi bulunamadi.");
            }

            if (!PurchaseOrderStatusWorkflow.CanEdit(purchaseOrder.Status))
            {
                return OperationResult.Failure("Satin alma siparisi guncellenemedi.", "Sadece taslak veya onayli satin alma siparisleri duzenlenebilir.");
            }

            var lineItems = await BuildLineItemsAsync(validItems.Select(x => new CreatePurchaseOrderItemDto
            {
                ProductId = x.ProductId,
                Quantity = x.Quantity,
                UnitPrice = x.UnitPrice
            }).ToList());

            var oldValues = BuildPurchaseOrderSnapshot(purchaseOrder);
            purchaseOrder.SupplierId = dto.SupplierId;
            purchaseOrder.WarehouseId = dto.WarehouseId;
            purchaseOrder.OrderDate = dto.OrderDate;
            purchaseOrder.ExpectedDeliveryDate = dto.ExpectedDeliveryDate;
            purchaseOrder.Notes = NormalizeNote(dto.Notes);
            purchaseOrder.TotalAmount = lineItems.Sum(x => x.LineTotal);
            purchaseOrder.UpdatedDate = DateTime.UtcNow;
            purchaseOrder.UpdatedByUserId = GetCurrentUserId();

            var existingItemsById = purchaseOrder.Items.ToDictionary(x => x.Id);
            var incomingItemIds = validItems
                .Where(x => x.Id.HasValue)
                .Select(x => x.Id!.Value)
                .ToHashSet();
            var lineItemsByProductId = lineItems.ToDictionary(x => x.ProductId);

            foreach (var existingItem in purchaseOrder.Items.ToList())
            {
                if (!incomingItemIds.Contains(existingItem.Id))
                {
                    _context.PurchaseOrderItems.Remove(existingItem);
                }
            }

            foreach (var item in validItems)
            {
                var lineItem = lineItemsByProductId[item.ProductId];

                if (item.Id.HasValue && existingItemsById.TryGetValue(item.Id.Value, out var existingItem))
                {
                    existingItem.ProductId = item.ProductId;
                    existingItem.Quantity = item.Quantity;
                    existingItem.UnitPrice = item.UnitPrice;
                    existingItem.LineTotal = lineItem.LineTotal;
                    existingItem.UpdatedDate = DateTime.UtcNow;
                }
                else
                {
                    purchaseOrder.Items.Add(new PurchaseOrderItem
                    {
                        ProductId = item.ProductId,
                        Quantity = item.Quantity,
                        UnitPrice = item.UnitPrice,
                        LineTotal = lineItem.LineTotal,
                        CreatedDate = DateTime.UtcNow
                    });
                }
            }

            await _context.SaveChangesAsync();
            await _auditService.WriteAsync(new AuditWriteDto
            {
                EntityName = AuditEntities.PurchaseOrder,
                EntityId = purchaseOrder.Id,
                Action = AuditActions.Update,
                OldValues = oldValues,
                NewValues = BuildPurchaseOrderSnapshot(purchaseOrder),
                AdditionalData = BuildPurchaseOrderMetadata(purchaseOrder)
            });
            await transaction.CommitAsync();

            return OperationResult.Success("Satin alma siparisi basariyla guncellendi.");
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync();
            _context.ChangeTracker.Clear();
            return OperationResult.Failure(
                "Satin alma siparisi guncellenemedi.",
                "Bu kayit baska bir kullanici tarafindan guncellendi. Sayfayi yenileyip tekrar deneyin.");
        }
        catch (DbUpdateException ex) when (FindSqlException(ex) is { Number: 2601 or 2627 })
        {
            await transaction.RollbackAsync();
            return OperationResult.Failure("Satin alma siparisi guncellenemedi.", "Ayni urun satin alma siparisinde birden fazla kez eklenemez.");
        }
        catch
        {
            await transaction.RollbackAsync();
            _context.ChangeTracker.Clear();
            throw;
        }
    }

    public async Task<PurchaseOrderDetailDto?> GetDetailAsync(int id)
    {
        var detail = await _context.PurchaseOrders
            .AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new PurchaseOrderDetailDto
            {
                Id = x.Id,
                RowVersion = x.RowVersion,
                PurchaseOrderNumber = x.PurchaseOrderNumber,
                SupplierId = x.SupplierId,
                SupplierName = x.Supplier.CompanyName,
                WarehouseId = x.WarehouseId,
                WarehouseName = x.Warehouse.Name,
                Status = x.Status.ToString(),
                OrderDate = x.OrderDate,
                ExpectedDeliveryDate = x.ExpectedDeliveryDate,
                Notes = x.Notes,
                ItemCount = x.Items.Count,
                TotalQuantity = x.Items.Sum(i => i.Quantity),
                TotalAmount = x.TotalAmount,
                CreatedDate = x.CreatedDate,
                UpdatedDate = x.UpdatedDate,
                Items = x.Items
                    .OrderBy(i => i.Id)
                    .Select(i => new PurchaseOrderItemDto
                    {
                        Id = i.Id,
                        ProductId = i.ProductId,
                        SKU = i.Product.SKU,
                        ProductName = i.Product.Name,
                        Quantity = i.Quantity,
                        UnitPrice = i.UnitPrice,
                        LineTotal = i.LineTotal
                    })
                    .ToList()
            })
            .FirstOrDefaultAsync();

        if (detail is not null)
        {
            detail.Timeline = _statusHistoryService is null
                ? []
                : await _statusHistoryService.GetPurchaseOrderTimelineAsync(id);
        }

        return detail;
    }

    public async Task<IReadOnlyList<PurchaseOrderStatusTransitionDto>> GetAllowedStatusTransitionsAsync(int id)
    {
        var status = await _context.PurchaseOrders
            .AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => (PurchaseOrderStatus?)x.Status)
            .FirstOrDefaultAsync();

        return status.HasValue
            ? PurchaseOrderStatusWorkflow.BuildTransitionDtos(status.Value)
            : [];
    }

    public async Task<OperationResult> ChangeStatusAsync(ChangePurchaseOrderStatusDto dto)
    {
        var newStatus = PurchaseOrderStatusWorkflow.ParseCode(dto.NewStatus);
        if (!newStatus.HasValue)
        {
            return OperationResult.Failure(InvalidTransitionMessage);
        }

        var isolationLevel = newStatus.Value == PurchaseOrderStatus.Received
            ? IsolationLevel.Serializable
            : IsolationLevel.ReadCommitted;

        await using var transaction = await _context.Database.BeginTransactionAsync(isolationLevel);

        try
        {
            var purchaseOrder = await _context.PurchaseOrders
                .Include(x => x.Items)
                .FirstOrDefaultAsync(x => x.Id == dto.PurchaseOrderId);

            if (purchaseOrder is null)
            {
                return OperationResult.Failure("Satin alma siparisi durumu guncellenemedi.", "Satin alma siparisi bulunamadi.");
            }

            var currentStatus = PurchaseOrderStatusWorkflow.Normalize(purchaseOrder.Status);
            if (currentStatus == newStatus.Value && newStatus.Value == PurchaseOrderStatus.Received)
            {
                return OperationResult.Failure(
                    "Satin alma siparisi durumu guncellenemedi.",
                    "Bu satin alma siparisi zaten teslim alindi.");
            }

            if (!PurchaseOrderStatusWorkflow.IsTransitionAllowed(currentStatus, newStatus.Value))
            {
                return OperationResult.Failure(InvalidTransitionMessage);
            }

            if (newStatus.Value == PurchaseOrderStatus.Received)
            {
                foreach (var item in purchaseOrder.Items.OrderBy(x => x.Id))
                {
                    var movementResult = await _stockMovementService.CreatePurchaseReceiptSafeAsync(
                        item.ProductId,
                        purchaseOrder.WarehouseId,
                        item.Quantity,
                        purchaseOrder.PurchaseOrderNumber,
                        DateTime.UtcNow);

                    if (!movementResult.Succeeded)
                    {
                        await transaction.RollbackAsync();
                        _context.ChangeTracker.Clear();

                        return OperationResult.Failure(
                            string.IsNullOrWhiteSpace(movementResult.Message)
                                ? "Satin alma siparisi durumu guncellenemedi."
                                : movementResult.Message,
                            movementResult.Errors.ToArray());
                    }
                }
            }

            var oldValues = new
            {
                Status = currentStatus.ToString(),
                purchaseOrder.Notes
            };

            purchaseOrder.Status = newStatus.Value;
            purchaseOrder.UpdatedDate = DateTime.UtcNow;
            purchaseOrder.UpdatedByUserId = GetCurrentUserId();

            if (!string.IsNullOrWhiteSpace(dto.Note))
            {
                purchaseOrder.Notes = MergeStatusNote(purchaseOrder.Notes, dto.Note);
            }

            if (_statusHistoryService is not null)
            {
                await _statusHistoryService.RecordPurchaseOrderStatusChangeAsync(
                    purchaseOrder.Id,
                    currentStatus,
                    newStatus.Value,
                    dto.Note);
            }

            if (dto.RowVersion is { Length: > 0 })
            {
                _context.Entry(purchaseOrder).Property(x => x.RowVersion).OriginalValue = dto.RowVersion;
            }
            await _context.SaveChangesAsync();
            await _auditService.WriteAsync(new AuditWriteDto
            {
                EntityName = AuditEntities.PurchaseOrder,
                EntityId = purchaseOrder.Id,
                Action = AuditActions.StatusChange,
                OldValues = oldValues,
                NewValues = new
                {
                    Status = purchaseOrder.Status.ToString(),
                    purchaseOrder.Notes
                },
                AdditionalData = new
                {
                    purchaseOrder.PurchaseOrderNumber,
                    PreviousStatus = PurchaseOrderStatusWorkflow.GetDisplayName(currentStatus),
                    NewStatus = PurchaseOrderStatusWorkflow.GetDisplayName(newStatus.Value),
                    purchaseOrder.TotalAmount
                }
            });

            if (newStatus.Value == PurchaseOrderStatus.Received)
            {
                await _auditService.WriteAsync(new AuditWriteDto
                {
                    EntityName = AuditEntities.PurchaseOrder,
                    EntityId = purchaseOrder.Id,
                    Action = AuditActions.Received,
                    AdditionalData = new
                    {
                        purchaseOrder.PurchaseOrderNumber,
                        purchaseOrder.WarehouseId,
                        ItemCount = purchaseOrder.Items.Count,
                        TotalQuantity = purchaseOrder.Items.Sum(x => x.Quantity)
                    }
                });

                await _notificationService.CreateAsync(new CreateNotificationDto
                {
                    Type = NotificationType.PurchaseReceived,
                    Priority = NotificationPriority.Normal,
                    Channel = NotificationChannel.InApp,
                    Title = $"Satin alma teslim alindi: {purchaseOrder.PurchaseOrderNumber}",
                    Message = "Mal kabul tamamlandi ve stok hareketleri islemi guncellendi.",
                    EntityType = AuditEntities.PurchaseOrder,
                    EntityId = purchaseOrder.Id,
                    RecipientRoles = [RoleConstants.Admin, RoleConstants.Manager, RoleConstants.Accounting],
                    CreatedByUserId = GetCurrentUserId(),
                    CreatedBy = GetCurrentUserName(),
                    DeepLink = $"/PurchaseOrders/Detail/{purchaseOrder.Id}"
                });
            }

            await _workflowService.RecordActionAsync(new ApprovalActionCommandDto
            {
                EntityName = AuditEntities.PurchaseOrder,
                EntityId = purchaseOrder.Id,
                Decision = newStatus.Value == PurchaseOrderStatus.Cancelled
                    ? ApprovalDecision.Cancel
                    : newStatus.Value == PurchaseOrderStatus.Completed
                        ? ApprovalDecision.Complete
                        : newStatus.Value == PurchaseOrderStatus.Received
                            ? ApprovalDecision.Apply
                            : ApprovalDecision.Approve,
                ToStepKey = newStatus.Value switch
                {
                    PurchaseOrderStatus.Approved => "Approved",
                    PurchaseOrderStatus.Ordered => "Submitted",
                    PurchaseOrderStatus.Received => "Received",
                    PurchaseOrderStatus.Completed => "Completed",
                    PurchaseOrderStatus.Cancelled => "Cancelled",
                    _ => newStatus.Value.ToString()
                },
                Note = dto.Note
            });

            await transaction.CommitAsync();

            if (newStatus.Value == PurchaseOrderStatus.Received)
            {
                await PublishReceivedUpdateAsync(purchaseOrder);
            }

            if (_cacheInvalidationService is not null)
            {
                await _cacheInvalidationService.InvalidatePurchaseOrdersAsync();
                await _cacheInvalidationService.InvalidateInventoryAsync();
                await _cacheInvalidationService.InvalidateDashboardAsync();
                await _cacheInvalidationService.InvalidateReportsAsync();
                await _cacheInvalidationService.InvalidateForecastsAsync();
            }

            return OperationResult.Success(
                $"Satin alma siparisi durumu {PurchaseOrderStatusWorkflow.GetDisplayName(currentStatus)} durumundan {PurchaseOrderStatusWorkflow.GetDisplayName(newStatus.Value)} durumuna guncellendi.");
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync();
            _context.ChangeTracker.Clear();
            return OperationResult.Failure(
                "Satin alma siparisi durumu guncellenemedi.",
                "Bu kayit baska bir kullanici tarafindan guncellendi. Sayfayi yenileyip tekrar deneyin.");
        }
        catch
        {
            await transaction.RollbackAsync();
            _context.ChangeTracker.Clear();
            throw;
        }
    }

    private async Task<OperationResult> ValidateLookupReferencesAsync(int supplierId, int warehouseId, IReadOnlyCollection<int> productIds)
    {
        var supplierExists = await _context.Suppliers.AnyAsync(x => x.Id == supplierId && x.IsActive);
        if (!supplierExists)
        {
            return OperationResult.Failure("Satin alma siparisi kaydedilemedi.", "Secilen tedarikci bulunamadi, silinmis veya aktif degil.");
        }

        var warehouseExists = await _context.Warehouses.AnyAsync(x => x.Id == warehouseId && x.IsActive);
        if (!warehouseExists)
        {
            return OperationResult.Failure("Satin alma siparisi kaydedilemedi.", "Secilen depo bulunamadi, silinmis veya aktif degil.");
        }

        var activeProductCount = await _context.Products.CountAsync(x => productIds.Contains(x.Id) && x.IsActive);
        if (activeProductCount != productIds.Count)
        {
            return OperationResult.Failure("Satin alma siparisi kaydedilemedi.", "Secilen urunlerden biri bulunamadi, silinmis veya aktif degil.");
        }

        return OperationResult.Success("Lookup dogrulamasi basarili.");
    }

    private async Task<List<PurchaseOrderItem>> BuildLineItemsAsync(IReadOnlyList<CreatePurchaseOrderItemDto> items)
    {
        var productIds = items.Select(x => x.ProductId).Distinct().ToList();
        var activeProductCount = await _context.Products
            .AsNoTracking()
            .CountAsync(x => productIds.Contains(x.Id) && x.IsActive);

        if (activeProductCount != productIds.Count)
        {
            throw new InvalidOperationException("Secilen urunlerden biri bulunamadi, silinmis veya aktif degil.");
        }

        return items.Select(item => new PurchaseOrderItem
        {
            ProductId = item.ProductId,
            Quantity = item.Quantity,
            UnitPrice = item.UnitPrice,
            LineTotal = item.Quantity * item.UnitPrice
        }).ToList();
    }

    private async Task<string> GeneratePurchaseOrderNumberAsync(int year)
    {
        var prefix = $"PO-{year}-";
        var lastNumber = await _context.PurchaseOrders
            .AsNoTracking()
            .Where(x => x.PurchaseOrderNumber.StartsWith(prefix))
            .OrderByDescending(x => x.PurchaseOrderNumber)
            .Select(x => x.PurchaseOrderNumber)
            .FirstOrDefaultAsync();

        var nextSequence = 1;
        if (!string.IsNullOrWhiteSpace(lastNumber))
        {
            var sequencePart = lastNumber[prefix.Length..];
            if (int.TryParse(sequencePart, out var parsedSequence))
            {
                nextSequence = parsedSequence + 1;
            }
        }

        return $"{prefix}{nextSequence:000000}";
    }

    private static OperationResult? ValidateDraftPayload<TItem>(
        int supplierId,
        int warehouseId,
        DateTime orderDate,
        DateTime? expectedDeliveryDate,
        IReadOnlyCollection<TItem> items)
    {
        if (supplierId <= 0)
        {
            return OperationResult.Failure("Satin alma siparisi kaydedilemedi.", "Tedarikci secimi zorunludur.");
        }

        if (warehouseId <= 0)
        {
            return OperationResult.Failure("Satin alma siparisi kaydedilemedi.", "Depo secimi zorunludur.");
        }

        if (items.Count == 0)
        {
            return OperationResult.Failure("Satin alma siparisi kaydedilemedi.", "Satin alma siparisinde en az 1 urun olmalidir.");
        }

        if (items.Any(x => ResolveProductId(x) <= 0))
        {
            return OperationResult.Failure("Satin alma siparisi kaydedilemedi.", "Her satin alma kaleminde gecerli bir urun secilmelidir.");
        }

        if (items.Any(x => ResolveQuantity(x) <= 0))
        {
            return OperationResult.Failure("Satin alma siparisi kaydedilemedi.", "Tum kalemlerde miktar 0'dan buyuk olmalidir.");
        }

        if (items.Any(x => ResolveUnitPrice(x) < 0))
        {
            return OperationResult.Failure("Satin alma siparisi kaydedilemedi.", "Tum kalemlerde birim fiyat 0 veya daha buyuk olmalidir.");
        }

        if (items.Any(x => ResolveUnitPrice(x) > MaxUnitPrice))
        {
            return OperationResult.Failure("Satin alma siparisi kaydedilemedi.", "Birim fiyat decimal sinirini asiyor.");
        }

        if (expectedDeliveryDate.HasValue && expectedDeliveryDate.Value.Date < orderDate.Date)
        {
            return OperationResult.Failure("Satin alma siparisi kaydedilemedi.", "Beklenen teslim tarihi siparis tarihinden once olamaz.");
        }

        return null;
    }

    private static int ResolveProductId<TItem>(TItem item)
    {
        return item switch
        {
            CreatePurchaseOrderItemDto createItem => createItem.ProductId,
            UpdatePurchaseOrderItemDto updateItem => updateItem.ProductId,
            _ => 0
        };
    }

    private static int ResolveQuantity<TItem>(TItem item)
    {
        return item switch
        {
            CreatePurchaseOrderItemDto createItem => createItem.Quantity,
            UpdatePurchaseOrderItemDto updateItem => updateItem.Quantity,
            _ => 0
        };
    }

    private static decimal ResolveUnitPrice<TItem>(TItem item)
    {
        return item switch
        {
            CreatePurchaseOrderItemDto createItem => createItem.UnitPrice,
            UpdatePurchaseOrderItemDto updateItem => updateItem.UnitPrice,
            _ => 0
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

    private static string? NormalizeNote(string? note)
    {
        return string.IsNullOrWhiteSpace(note) ? null : note.Trim();
    }

    private static string MergeStatusNote(string? currentNotes, string? note)
    {
        var trimmedNote = NormalizeNote(note);
        if (trimmedNote is null)
        {
            return currentNotes ?? string.Empty;
        }

        var noteLine = $"Durum Notu: {trimmedNote}";
        if (string.IsNullOrWhiteSpace(currentNotes))
        {
            return noteLine;
        }

        return currentNotes.Contains(noteLine, StringComparison.Ordinal)
            ? currentNotes
            : $"{currentNotes}{Environment.NewLine}{noteLine}";
    }

    private static bool IsRetryablePurchaseCreationException(Exception exception)
    {
        if (exception is DbUpdateException)
        {
            return true;
        }

        return FindSqlException(exception) is { Number: 1205 or 2601 or 2627 };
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

    private static int GetStatusCount(IEnumerable<StatusCountRow> statusCounts, PurchaseOrderStatus status)
    {
        foreach (var item in statusCounts)
        {
            if (item.Status == status)
            {
                return item.Count;
            }
        }

        return 0;
    }

    private static IReadOnlyList<PurchaseOrderStatusCountDto> BuildStatusSummary(IEnumerable<StatusCountRow> statusCounts)
    {
        var result = new List<PurchaseOrderStatusCountDto>();
        foreach (var status in Enum.GetValues<PurchaseOrderStatus>())
        {
            result.Add(new PurchaseOrderStatusCountDto
            {
                Status = status.ToString(),
                DisplayName = PurchaseOrderStatusWorkflow.GetDisplayName(status),
                Count = GetStatusCount(statusCounts, status)
            });
        }

        return result;
    }

    private static object BuildPurchaseOrderSnapshot(PurchaseOrder purchaseOrder)
    {
        return new
        {
            purchaseOrder.PurchaseOrderNumber,
            purchaseOrder.SupplierId,
            purchaseOrder.WarehouseId,
            Status = purchaseOrder.Status.ToString(),
            purchaseOrder.OrderDate,
            purchaseOrder.ExpectedDeliveryDate,
            purchaseOrder.TotalAmount,
            purchaseOrder.Notes,
            ItemCount = purchaseOrder.Items?.Count ?? 0,
            purchaseOrder.UpdatedDate
        };
    }

    private static object BuildPurchaseOrderMetadata(PurchaseOrder purchaseOrder)
    {
        return new
        {
            purchaseOrder.PurchaseOrderNumber,
            purchaseOrder.SupplierId,
            purchaseOrder.WarehouseId,
            Status = PurchaseOrderStatusWorkflow.GetDisplayName(purchaseOrder.Status),
            ItemCount = purchaseOrder.Items?.Count ?? 0,
            purchaseOrder.TotalAmount
        };
    }

    private async Task PublishReceivedUpdateAsync(PurchaseOrder purchaseOrder)
    {
        try
        {
            var trCulture = CultureInfo.GetCultureInfo("tr-TR");
            var todayLabel = DateTime.UtcNow.ToString("dd MMM", trCulture);
            var totalQuantity = purchaseOrder.Items.Sum(x => x.Quantity);
            var warehouseName = await _context.Warehouses
                .AsNoTracking()
                .Where(x => x.Id == purchaseOrder.WarehouseId)
                .Select(x => x.Name)
                .FirstOrDefaultAsync() ?? "Depo";
            var currentUserName = GetCurrentUserName();
            var currentUserRole = _httpContextAccessor.HttpContext?.User?.FindFirstValue(ClaimTypes.Role) ?? "System";

            await _dashboardBroadcaster.BroadcastAsync(new DashboardLiveUpdateDto
            {
                EventType = "purchase-received",
                KpiDeltas =
                [
                    new DashboardKpiDeltaDto { Key = "stock-quantity", Delta = totalQuantity },
                    new DashboardKpiDeltaDto { Key = "today-stock-in", Delta = totalQuantity },
                    new DashboardKpiDeltaDto { Key = "recent-movements", Delta = purchaseOrder.Items.Count }
                ],
                ChartDeltas =
                [
                    new DashboardChartDeltaDto
                    {
                        ChartKey = "stockMovementInOut",
                        Label = todayLabel,
                        SeriesDeltas =
                        [
                            new DashboardChartSeriesDeltaDto { SeriesLabel = "Giris", Delta = totalQuantity }
                        ]
                    },
                    new DashboardChartDeltaDto
                    {
                        ChartKey = "warehouseStock",
                        Label = warehouseName,
                        SeriesDeltas =
                        [
                            new DashboardChartSeriesDeltaDto { SeriesLabel = "Stok Miktari", Delta = totalQuantity }
                        ]
                    }
                ],
                Activities =
                [
                    new AuditActivityDto
                    {
                        EntityName = AuditEntities.PurchaseOrder,
                        EntityId = purchaseOrder.Id,
                        Action = AuditActions.Received,
                        UserName = currentUserName,
                        Role = currentUserRole,
                        TimestampUtc = DateTime.UtcNow,
                        Success = true,
                        Icon = "bi bi-box-arrow-in-down",
                        Title = "Satin alma teslim alindi",
                        Description = $"{purchaseOrder.PurchaseOrderNumber} icin mal kabul tamamlandi.",
                        DetailUrl = $"/PurchaseOrders/Detail/{purchaseOrder.Id}"
                    }
                ]
            });
        }
        catch
        {
        }
    }
}
