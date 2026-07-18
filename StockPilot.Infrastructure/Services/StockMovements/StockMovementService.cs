using System.Data;
using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Data.SqlClient;
using Microsoft.AspNetCore.Http;
using System.Security.Claims;
using StockPilot.Application.Audits.Dtos;
using StockPilot.Application.Audits.Services;
using StockPilot.Application.Common.Services;
using StockPilot.Application.Dashboard;
using StockPilot.Application.Dashboard.Services;
using StockPilot.Application.Notifications.Dtos;
using StockPilot.Application.Notifications.Services;
using StockPilot.Application.StockMovements.Dtos;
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

namespace StockPilot.Infrastructure.Services.StockMovements;

public class StockMovementService : IStockMovementService
{
    private const string DefaultShelfCode = "GENEL";
    private const string AdjustmentMetadataPrefix = "[ADJMETA:";
    private const string OrderShipmentDescription = "Otomatik siparis cikisi";
    private const string PurchaseReceiptDescription = "Otomatik satin alma stok girisi";
    private const string ReturnReceiptDescription = "Otomatik iade stok girisi";
    private const string PurchaseReceiptPrefix = "PO-";
    private readonly IAuditService _auditService;
    private readonly AppDbContext _context;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly INotificationService _notificationService;
    private readonly IDashboardBroadcaster _dashboardBroadcaster;
    private readonly ICacheInvalidationService? _cacheInvalidationService;
    private readonly IWorkflowService _workflowService;

    public StockMovementService(AppDbContext context, IAuditService auditService, INotificationService notificationService, IHttpContextAccessor httpContextAccessor, IDashboardBroadcaster dashboardBroadcaster, IWorkflowService workflowService, ICacheInvalidationService? cacheInvalidationService = null)
    {
        _context = context;
        _auditService = auditService;
        _notificationService = notificationService;
        _httpContextAccessor = httpContextAccessor;
        _dashboardBroadcaster = dashboardBroadcaster;
        _cacheInvalidationService = cacheInvalidationService;
        _workflowService = workflowService;
    }

    public StockMovementService(AppDbContext context, IAuditService auditService, IHttpContextAccessor httpContextAccessor, IDashboardBroadcaster dashboardBroadcaster, IWorkflowService workflowService)
        : this(context, auditService, NullNotificationService.Instance, httpContextAccessor, dashboardBroadcaster, workflowService, null)
    {
    }

    public StockMovementService(AppDbContext context, IAuditService auditService, IWorkflowService workflowService)
        : this(context, auditService, NullNotificationService.Instance, new HttpContextAccessor(), NullDashboardBroadcaster.Instance, workflowService, null)
    {
    }

    public async Task<PagedResult<StockMovementListDto>> GetPagedAsync(StockMovementFilterDto filter)
    {
        var page = filter.Page <= 0 ? 1 : filter.Page;
        var pageSize = filter.PageSize <= 0 ? 20 : filter.PageSize;

        var query = _context.StockMovements
            .AsNoTracking()
            .Include(x => x.Product)
            .Include(x => x.Warehouse)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var searchTerm = filter.SearchTerm.Trim();
            query = query.Where(x =>
                x.Product.SKU.Contains(searchTerm) ||
                x.Product.Name.Contains(searchTerm) ||
                (x.ReferenceNo != null && x.ReferenceNo.Contains(searchTerm)) ||
                (x.Description != null && x.Description.Contains(searchTerm)));
        }

        if (filter.WarehouseId.HasValue)
        {
            query = query.Where(x => x.WarehouseId == filter.WarehouseId.Value);
        }

        if (filter.ProductId.HasValue)
        {
            query = query.Where(x => x.ProductId == filter.ProductId.Value);
        }

        if (filter.MovementType.HasValue)
        {
            query = query.Where(x => x.MovementType == filter.MovementType.Value);
        }

        if (filter.DateFrom.HasValue)
        {
            var fromDate = filter.DateFrom.Value.Date;
            query = query.Where(x => x.MovementDate >= fromDate);
        }

        if (filter.DateTo.HasValue)
        {
            var toDateExclusive = filter.DateTo.Value.Date.AddDays(1);
            query = query.Where(x => x.MovementDate < toDateExclusive);
        }

        var totalCount = await query.CountAsync();

        var movementRows = await query
            .OrderByDescending(x => x.MovementDate)
            .ThenByDescending(x => x.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new
            {
                x.Id,
                x.ProductId,
                SKU = x.Product.SKU,
                ProductName = x.Product.Name,
                x.WarehouseId,
                WarehouseName = x.Warehouse.Name,
                x.MovementType,
                x.Quantity,
                x.PreviousQuantity,
                x.NewQuantity,
                x.SignedQuantity,
                x.Description,
                x.ReferenceNo,
                x.MovementDate,
                x.CreatedDate
            })
            .ToListAsync();

        var items = movementRows
            .Select(x => new StockMovementListDto
            {
                Id = x.Id,
                ProductId = x.ProductId,
                SKU = x.SKU,
                ProductName = x.ProductName,
                WarehouseId = x.WarehouseId,
                WarehouseName = x.WarehouseName,
                MovementType = x.MovementType,
                Quantity = x.Quantity,
                SignedQuantity = x.SignedQuantity ?? GetSignedQuantity(x.MovementType, x.Quantity, x.Description),
                PreviousQuantity = x.PreviousQuantity,
                NewQuantity = x.NewQuantity,
                Description = StripAdjustmentMetadata(x.Description),
                ReferenceNo = x.ReferenceNo,
                MovementDate = x.MovementDate,
                CreatedDate = x.CreatedDate
            })
            .ToList();

        return new PagedResult<StockMovementListDto>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = totalCount == 0 ? 1 : (int)Math.Ceiling(totalCount / (double)pageSize)
        };
    }

    public async Task<OperationResult> CreateAsync(CreateStockMovementDto dto)
    {
        if (!dto.MovementType.HasValue)
        {
            return OperationResult.Failure("Stok hareketi kaydedilemedi.", "Hareket turu secimi zorunludur.");
        }

        if (!dto.MovementDate.HasValue)
        {
            return OperationResult.Failure("Stok hareketi kaydedilemedi.", "Hareket tarihi zorunludur.");
        }

        var movementType = dto.MovementType.Value;
        if (movementType == StockMovementType.Adjustment)
        {
            if (!dto.TargetQuantity.HasValue)
            {
                return OperationResult.Failure("Stok hareketi kaydedilemedi.", "Hedef stok miktari zorunludur.");
            }

            if (dto.TargetQuantity.Value < 0)
            {
                return OperationResult.Failure("Stok hareketi kaydedilemedi.", "Hedef stok miktari 0 veya daha buyuk olmalidir.");
            }
        }
        else if (dto.Quantity <= 0)
        {
            return OperationResult.Failure("Stok hareketi kaydedilemedi.", "Miktar 0'dan buyuk olmalidir.");
        }

        var ownsTransaction = _context.Database.CurrentTransaction is null;
        IDbContextTransaction? transaction = ownsTransaction
            ? await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable)
            : null;

        try
        {
            var product = await _context.Products
                .FirstOrDefaultAsync(x => x.Id == dto.ProductId && x.IsActive);

            if (product is null)
            {
                    if (transaction is not null)
                    {
                        await transaction.RollbackAsync();
                    }
                    return OperationResult.Failure("Stok hareketi kaydedilemedi.", "Secilen urun kaydi bulunamadi veya aktif degil.");
                }

            var warehouse = await _context.Warehouses
                .FirstOrDefaultAsync(x => x.Id == dto.WarehouseId && x.IsActive);

            if (warehouse is null)
            {
                if (transaction is not null)
                {
                    await transaction.RollbackAsync();
                }
                return OperationResult.Failure("Stok hareketi kaydedilemedi.", "Secilen depo kaydi bulunamadi veya aktif degil.");
            }

            if (movementType == StockMovementType.Adjustment)
            {
                var workflowPayload = new StockAdjustmentWorkflowPayloadDto
                {
                    ProductId = dto.ProductId,
                    WarehouseId = dto.WarehouseId,
                    TargetQuantity = dto.TargetQuantity,
                    MovementType = movementType,
                    Description = dto.Description,
                    ReferenceNo = dto.ReferenceNo,
                    MovementDate = dto.MovementDate.Value
                };

                await _workflowService.EnsureInstanceAsync(new WorkflowInstanceCommandDto
                {
                    EntityName = AuditEntities.StockAdjustment,
                    EntityId = 0,
                    EntityDisplayName = $"{product.Name} / {warehouse.Name}",
                    WorkflowName = "Stock Adjustment Approval",
                    InitialStepKey = "WaitingApproval",
                    InitialStatus = WorkflowInstanceStatus.WaitingApproval,
                    Priority = dto.TargetQuantity.HasValue && dto.TargetQuantity.Value >= 50 ? "High" : "Normal",
                    PayloadJson = JsonSerializer.Serialize(workflowPayload)
                });

                if (transaction is not null)
                {
                    await transaction.CommitAsync();
                }

                return OperationResult.Success("Stok duzeltme onaya gonderildi.");
            }

            var stock = await _context.Stocks
                .OrderBy(x => x.Id)
                .FirstOrDefaultAsync(x => x.ProductId == dto.ProductId && x.WarehouseId == dto.WarehouseId);

            if (stock is null)
            {
                var isDecreaseWithoutStock = movementType != StockMovementType.Adjustment &&
                                            GetSignedQuantity(movementType, dto.Quantity, null) < 0;

                if (isDecreaseWithoutStock)
                {
                    if (transaction is not null)
                    {
                        await transaction.RollbackAsync();
                    }
                    return OperationResult.Failure("Stok hareketi kaydedilemedi.", "Bu urun icin secilen depoda stok kaydi bulunmuyor.");
                }

                var shelfId = await EnsureDefaultShelfAsync(dto.WarehouseId);
                stock = new Stock
                {
                    ProductId = dto.ProductId,
                    WarehouseId = dto.WarehouseId,
                    ShelfId = shelfId,
                    Quantity = 0,
                    CreatedDate = DateTime.UtcNow
                };

                _context.Stocks.Add(stock);
            }

            var previousQuantity = stock.Quantity;
            var signedQuantity = GetSignedQuantity(movementType, dto.Quantity, null, previousQuantity, dto.TargetQuantity);
            if (!signedQuantity.HasValue)
            {
                if (transaction is not null)
                {
                    await transaction.RollbackAsync();
                }
                return OperationResult.Failure("Stok hareketi kaydedilemedi.", "Duzeltme hareketi bu surumde desteklenmiyor.");
            }

            var newQuantity = movementType == StockMovementType.Adjustment
                ? dto.TargetQuantity!.Value
                : previousQuantity + signedQuantity.Value;

            if (movementType == StockMovementType.Adjustment && signedQuantity.Value == 0)
            {
                if (transaction is not null)
                {
                    await transaction.RollbackAsync();
                }
                return OperationResult.Failure("Stok hareketi kaydedilemedi.", "Hedef stok miktari mevcut stok miktariyla ayni.");
            }

            if (newQuantity < 0)
            {
                if (transaction is not null)
                {
                    await transaction.RollbackAsync();
                }
                return OperationResult.Failure("Stok hareketi kaydedilemedi.", $"Yetersiz stok. Mevcut stok miktari: {previousQuantity}");
            }

            stock.Quantity = newQuantity;
            stock.UpdatedDate = DateTime.UtcNow;

            var movement = new StockMovement
            {
                ProductId = dto.ProductId,
                WarehouseId = dto.WarehouseId,
                ShelfId = stock.ShelfId,
                MovementType = movementType,
                Quantity = movementType == StockMovementType.Adjustment ? Math.Abs(signedQuantity.Value) : dto.Quantity,
                PreviousQuantity = previousQuantity,
                NewQuantity = newQuantity,
                SignedQuantity = signedQuantity,
                Description = BuildDescription(dto.Description, movementType, previousQuantity, newQuantity, signedQuantity.Value),
                ReferenceNo = string.IsNullOrWhiteSpace(dto.ReferenceNo) ? null : dto.ReferenceNo.Trim(),
                ReceiptDedupKey = BuildReceiptDedupKey(dto.ReferenceNo, dto.ProductId, dto.WarehouseId, movementType),
                MovementDate = dto.MovementDate.Value,
                CreatedDate = DateTime.UtcNow
            };

            _context.StockMovements.Add(movement);
            await _context.SaveChangesAsync();
            await _auditService.WriteAsync(new AuditWriteDto
            {
                EntityName = AuditEntities.StockMovement,
                EntityId = movement.Id,
                Action = AuditActions.Create,
                NewValues = new
                {
                    movement.ProductId,
                    movement.WarehouseId,
                    MovementType = movement.MovementType.ToString(),
                    movement.Quantity,
                    SignedQuantity = signedQuantity,
                    PreviousQuantity = previousQuantity,
                    NewQuantity = newQuantity,
                    movement.ReferenceNo,
                    movement.Description,
                    movement.MovementDate
                },
                AdditionalData = new
                {
                    ProductId = movement.ProductId,
                    WarehouseId = movement.WarehouseId,
                    MovementType = movement.MovementType.ToString(),
                    movement.ReferenceNo,
                    SignedQuantity = signedQuantity,
                    PreviousQuantity = previousQuantity,
                    NewQuantity = newQuantity
                }
            });

            await NotifyCriticalStockAsync(product, warehouse, stock);

            if (transaction is not null)
            {
                await transaction.CommitAsync();
                await PublishMovementUpdateAsync(product, warehouse, movement, previousQuantity, newQuantity, signedQuantity.Value);
            }

            if (_cacheInvalidationService is not null)
            {
                await _cacheInvalidationService.InvalidateInventoryAsync();
                await _cacheInvalidationService.InvalidateDashboardAsync();
                await _cacheInvalidationService.InvalidateReportsAsync();
                await _cacheInvalidationService.InvalidateForecastsAsync();
            }

            var successMessage = movementType == StockMovementType.Adjustment
                ? $"Stok {previousQuantity} seviyesinden {newQuantity} seviyesine duzeltildi."
                : "Stok hareketi basariyla kaydedildi.";

            return OperationResult.Success(successMessage);
        }
        catch (DbUpdateException)
        {
            if (transaction is not null)
            {
                await transaction.RollbackAsync();
            }
            return OperationResult.Failure("Stok hareketi kaydedilemedi.", "Stok hareketi veritabanina yazilamadi.");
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

    public async Task<OperationResult> ApplyAdjustmentAsync(CreateStockMovementDto dto)
    {
        if (dto.MovementType != StockMovementType.Adjustment)
        {
            return OperationResult.Failure("Stok hareketi kaydedilemedi.", "Duzeltme uygulamasi yalnizca Adjustment turu icin kullanilabilir.");
        }

        if (!dto.TargetQuantity.HasValue)
        {
            return OperationResult.Failure("Stok hareketi kaydedilemedi.", "Hedef stok miktari zorunludur.");
        }

        if (dto.TargetQuantity.Value < 0)
        {
            return OperationResult.Failure("Stok hareketi kaydedilemedi.", "Hedef stok miktari 0 veya daha buyuk olmalidir.");
        }

        var ownsTransaction = _context.Database.CurrentTransaction is null;
        IDbContextTransaction? transaction = ownsTransaction
            ? await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable)
            : null;

        try
        {
            var product = await _context.Products
                .FirstOrDefaultAsync(x => x.Id == dto.ProductId && x.IsActive);

            if (product is null)
            {
                if (transaction is not null)
                {
                    await transaction.RollbackAsync();
                }

                return OperationResult.Failure("Stok hareketi kaydedilemedi.", "Secilen urun kaydi bulunamadi veya aktif degil.");
            }

            var warehouse = await _context.Warehouses
                .FirstOrDefaultAsync(x => x.Id == dto.WarehouseId && x.IsActive);

            if (warehouse is null)
            {
                if (transaction is not null)
                {
                    await transaction.RollbackAsync();
                }

                return OperationResult.Failure("Stok hareketi kaydedilemedi.", "Secilen depo kaydi bulunamadi veya aktif degil.");
            }

            var stock = await _context.Stocks
                .OrderBy(x => x.Id)
                .FirstOrDefaultAsync(x => x.ProductId == dto.ProductId && x.WarehouseId == dto.WarehouseId);

            if (stock is null)
            {
                var shelfId = await EnsureDefaultShelfAsync(dto.WarehouseId);
                stock = new Stock
                {
                    ProductId = dto.ProductId,
                    WarehouseId = dto.WarehouseId,
                    ShelfId = shelfId,
                    Quantity = 0,
                    CreatedDate = DateTime.UtcNow
                };

                _context.Stocks.Add(stock);
            }

            var previousQuantity = stock.Quantity;
            var signedQuantity = dto.TargetQuantity.Value - previousQuantity;

            if (signedQuantity == 0)
            {
                if (transaction is not null)
                {
                    await transaction.RollbackAsync();
                }

                return OperationResult.Failure("Stok hareketi kaydedilemedi.", "Hedef stok miktari mevcut stok miktariyla ayni.");
            }

            var newQuantity = dto.TargetQuantity.Value;
            if (newQuantity < 0)
            {
                if (transaction is not null)
                {
                    await transaction.RollbackAsync();
                }

                return OperationResult.Failure("Stok hareketi kaydedilemedi.", $"Yetersiz stok. Mevcut stok miktari: {previousQuantity}");
            }

            stock.Quantity = newQuantity;
            stock.UpdatedDate = DateTime.UtcNow;

            var referenceNo = string.IsNullOrWhiteSpace(dto.ReferenceNo)
                ? $"WF-STOCK-ADJ-{Guid.NewGuid():N}"
                : dto.ReferenceNo.Trim();

            var movement = new StockMovement
            {
                ProductId = dto.ProductId,
                WarehouseId = dto.WarehouseId,
                ShelfId = stock.ShelfId,
                MovementType = StockMovementType.Adjustment,
                Quantity = Math.Abs(signedQuantity),
                PreviousQuantity = previousQuantity,
                NewQuantity = newQuantity,
                SignedQuantity = signedQuantity,
                Description = BuildDescription(dto.Description, StockMovementType.Adjustment, previousQuantity, newQuantity, signedQuantity),
                ReferenceNo = referenceNo,
                MovementDate = dto.MovementDate!.Value,
                CreatedDate = DateTime.UtcNow
            };

            _context.StockMovements.Add(movement);
            await _context.SaveChangesAsync();

            await _auditService.WriteAsync(new AuditWriteDto
            {
                EntityName = AuditEntities.StockMovement,
                EntityId = movement.Id,
                Action = AuditActions.Create,
                NewValues = new
                {
                    movement.ProductId,
                    movement.WarehouseId,
                    MovementType = movement.MovementType.ToString(),
                    movement.Quantity,
                    SignedQuantity = signedQuantity,
                    PreviousQuantity = previousQuantity,
                    NewQuantity = newQuantity,
                    movement.ReferenceNo,
                    movement.Description,
                    movement.MovementDate
                },
                AdditionalData = new
                {
                    ProductId = movement.ProductId,
                    WarehouseId = movement.WarehouseId,
                    MovementType = movement.MovementType.ToString(),
                    movement.ReferenceNo,
                    SignedQuantity = signedQuantity,
                    PreviousQuantity = previousQuantity,
                    NewQuantity = newQuantity,
                    AppliedFromWorkflow = true
                }
            });

            await _auditService.WriteAsync(new AuditWriteDto
            {
                EntityName = AuditEntities.Stock,
                EntityId = stock.Id,
                Action = AuditActions.StockApplied,
                OldValues = new
                {
                    stock.ProductId,
                    stock.WarehouseId,
                    Quantity = previousQuantity
                },
                NewValues = new
                {
                    stock.ProductId,
                    stock.WarehouseId,
                    Quantity = newQuantity
                },
                AdditionalData = new
                {
                    ProductId = stock.ProductId,
                    stock.WarehouseId,
                    SignedQuantity = signedQuantity,
                    movement.ReferenceNo,
                    movement.Description,
                    AppliedFromWorkflow = true
                }
            });

            await NotifyCriticalStockAsync(product, warehouse, stock);

            if (transaction is not null)
            {
                await transaction.CommitAsync();
                await PublishMovementUpdateAsync(product, warehouse, movement, previousQuantity, newQuantity, signedQuantity);
            }

            if (_cacheInvalidationService is not null)
            {
                await _cacheInvalidationService.InvalidateInventoryAsync();
                await _cacheInvalidationService.InvalidateDashboardAsync();
                await _cacheInvalidationService.InvalidateReportsAsync();
                await _cacheInvalidationService.InvalidateForecastsAsync();
            }

            return OperationResult.Success("Stok duzeltmesi uygulandi.");
        }
        catch (DbUpdateException)
        {
            if (transaction is not null)
            {
                await transaction.RollbackAsync();
            }

            return OperationResult.Failure("Stok hareketi kaydedilemedi.", "Stok hareketi veritabanina yazilamadi.");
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

    public async Task<OperationResult> CreateOrderShipmentAsync(string orderNo, int productId, int quantity, DateTime movementDate)
    {
        if (string.IsNullOrWhiteSpace(orderNo))
        {
            return OperationResult.Failure("Stok hareketi kaydedilemedi.", "Siparis referansi zorunludur.");
        }

        if (quantity <= 0)
        {
            return OperationResult.Failure("Stok hareketi kaydedilemedi.", "Miktar 0'dan buyuk olmalidir.");
        }

        var normalizedOrderNo = orderNo.Trim();
        var existingMovement = await _context.StockMovements
            .AsNoTracking()
            .AnyAsync(x =>
                x.ProductId == productId &&
                x.MovementType == StockMovementType.Out &&
                x.ReferenceNo == normalizedOrderNo);

        if (existingMovement)
        {
            return OperationResult.Success("Siparis cikis hareketi daha once olusturulmus.");
        }

        var warehouseId = await ResolveOrderShipmentWarehouseIdAsync(productId, quantity);
        if (!warehouseId.HasValue)
        {
            return OperationResult.Failure("Yetersiz stok");
        }

        return await CreateAsync(new CreateStockMovementDto
        {
            ProductId = productId,
            WarehouseId = warehouseId.Value,
            MovementType = StockMovementType.Out,
            Quantity = quantity,
            Description = OrderShipmentDescription,
            ReferenceNo = normalizedOrderNo,
            MovementDate = movementDate
        });
    }

    public async Task<OperationResult> CreatePurchaseReceiptAsync(int productId, int warehouseId, decimal quantity, string purchaseOrderNumber, DateTime movementDate)
    {
        if (string.IsNullOrWhiteSpace(purchaseOrderNumber))
        {
            return OperationResult.Failure("Stok hareketi kaydedilemedi.", "Satin alma referansi zorunludur.");
        }

        if (quantity <= 0)
        {
            return OperationResult.Failure("Stok hareketi kaydedilemedi.", "Miktar 0'dan buyuk olmalidir.");
        }

        if (quantity % 1 != 0)
        {
            return OperationResult.Failure("Stok hareketi kaydedilemedi.", "Mal kabul miktari tam sayi olmalidir.");
        }

        var normalizedReferenceNo = purchaseOrderNumber.Trim();
        var existingMovement = await _context.StockMovements
            .AsNoTracking()
            .AnyAsync(x =>
                x.ProductId == productId &&
                x.WarehouseId == warehouseId &&
                x.MovementType == StockMovementType.In &&
                x.ReferenceNo == normalizedReferenceNo);

        if (existingMovement)
        {
            return OperationResult.Failure("Stok hareketi kaydedilemedi.", "Bu mal kabul icin stok giris hareketi daha once olusturulmus.");
        }

        return await CreateAsync(new CreateStockMovementDto
        {
            ProductId = productId,
            WarehouseId = warehouseId,
            MovementType = StockMovementType.In,
            Quantity = Convert.ToInt32(quantity),
            Description = PurchaseReceiptDescription,
            ReferenceNo = normalizedReferenceNo,
            MovementDate = movementDate
        });
    }

    public async Task<OperationResult> CreatePurchaseReceiptSafeAsync(int productId, int warehouseId, decimal quantity, string purchaseOrderNumber, DateTime movementDate)
    {
        try
        {
            return await CreatePurchaseReceiptAsync(productId, warehouseId, quantity, purchaseOrderNumber, movementDate);
        }
        catch (DbUpdateException ex) when (FindSqlException(ex) is { Number: 2601 or 2627 })
        {
            return OperationResult.Failure(
                "Stok hareketi kaydedilemedi.",
                "Bu satin alma siparisi icin mal kabul islemi daha once uygulanmis.");
        }
    }

    public async Task<OperationResult> CreateReturnReceiptAsync(int productId, int warehouseId, decimal quantity, string returnNo, DateTime movementDate)
    {
        if (string.IsNullOrWhiteSpace(returnNo))
        {
            return OperationResult.Failure("Stok hareketi kaydedilemedi.", "Iade referansi zorunludur.");
        }

        if (quantity <= 0)
        {
            return OperationResult.Failure("Stok hareketi kaydedilemedi.", "Miktar 0'dan buyuk olmalidir.");
        }

        if (quantity % 1 != 0)
        {
            return OperationResult.Failure("Stok hareketi kaydedilemedi.", "Iade miktari tam sayi olmalidir.");
        }

        var normalizedReturnNo = returnNo.Trim();
        var existingMovement = await _context.StockMovements
            .AsNoTracking()
            .AnyAsync(x =>
                x.ProductId == productId &&
                x.MovementType == StockMovementType.ReturnIn &&
                x.ReferenceNo == normalizedReturnNo);

        if (existingMovement)
        {
            return OperationResult.Failure("Stok hareketi kaydedilemedi.", "Bu iade urunu icin stok giris hareketi daha once olusturulmus.");
        }

        return await CreateAsync(new CreateStockMovementDto
        {
            ProductId = productId,
            WarehouseId = warehouseId,
            MovementType = StockMovementType.ReturnIn,
            Quantity = Convert.ToInt32(quantity),
            Description = ReturnReceiptDescription,
            ReferenceNo = normalizedReturnNo,
            MovementDate = movementDate
        });
    }

    public async Task<StockMovementDetailDto?> GetDetailAsync(int id)
    {
        var movement = await _context.StockMovements
            .AsNoTracking()
            .Include(x => x.Product)
            .Include(x => x.Warehouse)
            .Where(x => x.Id == id)
            .Select(x => new
            {
                x.Id,
                x.ProductId,
                SKU = x.Product.SKU,
                ProductName = x.Product.Name,
                x.WarehouseId,
                WarehouseName = x.Warehouse.Name,
                x.MovementType,
                x.Quantity,
                x.PreviousQuantity,
                x.NewQuantity,
                x.SignedQuantity,
                x.Description,
                x.ReferenceNo,
                x.MovementDate,
                x.CreatedDate
            })
            .FirstOrDefaultAsync();

        if (movement is null)
        {
            return null;
        }

        return new StockMovementDetailDto
        {
            Id = movement.Id,
            ProductId = movement.ProductId,
            SKU = movement.SKU,
            ProductName = movement.ProductName,
            WarehouseId = movement.WarehouseId,
            WarehouseName = movement.WarehouseName,
            MovementType = movement.MovementType,
            Quantity = movement.Quantity,
            SignedQuantity = movement.SignedQuantity ?? GetSignedQuantity(movement.MovementType, movement.Quantity, movement.Description),
            PreviousQuantity = movement.PreviousQuantity,
            NewQuantity = movement.NewQuantity,
            Description = StripAdjustmentMetadata(movement.Description),
            ReferenceNo = movement.ReferenceNo,
            MovementDate = movement.MovementDate,
            CreatedDate = movement.CreatedDate
        };
    }

    private static int? GetSignedQuantity(
        StockMovementType movementType,
        int quantity,
        string? description,
        int? previousQuantity = null,
        int? targetQuantity = null)
    {
        return movementType switch
        {
            StockMovementType.In => quantity,
            StockMovementType.ReturnIn => quantity,
            StockMovementType.Out => -quantity,
            StockMovementType.DamageOut => -quantity,
            StockMovementType.Adjustment when previousQuantity.HasValue && targetQuantity.HasValue => targetQuantity.Value - previousQuantity.Value,
            StockMovementType.Adjustment => GetSignedQuantityFromMetadata(description),
            _ => null
        };
    }

    private static string? BuildDescription(string? description, StockMovementType movementType, int previousQuantity, int newQuantity, int signedQuantity)
    {
        var trimmedDescription = string.IsNullOrWhiteSpace(description) ? null : description.Trim();

        if (movementType != StockMovementType.Adjustment)
        {
            return trimmedDescription;
        }

        var metadata = $"{AdjustmentMetadataPrefix}FROM={previousQuantity};TO={newQuantity};SIGNED={signedQuantity}]";
        return string.IsNullOrWhiteSpace(trimmedDescription)
            ? metadata
            : $"{trimmedDescription}{Environment.NewLine}{metadata}";
    }

    private static string? StripAdjustmentMetadata(string? description)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            return description;
        }

        var lines = description
            .Split([Environment.NewLine], StringSplitOptions.None)
            .Where(x => !x.StartsWith(AdjustmentMetadataPrefix, StringComparison.Ordinal))
            .ToArray();

        var result = string.Join(Environment.NewLine, lines).Trim();
        return string.IsNullOrWhiteSpace(result) ? null : result;
    }

    private static int? GetSignedQuantityFromMetadata(string? description)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            return null;
        }

        var markerIndex = description.IndexOf(AdjustmentMetadataPrefix, StringComparison.Ordinal);
        if (markerIndex < 0)
        {
            return null;
        }

        var marker = description[markerIndex..];
        var signedPrefix = "SIGNED=";
        var signedIndex = marker.IndexOf(signedPrefix, StringComparison.Ordinal);
        if (signedIndex < 0)
        {
            return null;
        }

        var signedValueStart = signedIndex + signedPrefix.Length;
        var signedValueEnd = marker.IndexOf(']', signedValueStart);
        if (signedValueEnd < 0)
        {
            return null;
        }

        var signedValue = marker[signedValueStart..signedValueEnd];
        return int.TryParse(signedValue, out var parsedSignedValue) ? parsedSignedValue : null;
    }

    private async Task<int> EnsureDefaultShelfAsync(int warehouseId)
    {
        var existingShelfId = await _context.Shelves
            .Where(x => x.WarehouseId == warehouseId && x.Code == DefaultShelfCode)
            .OrderBy(x => x.Id)
            .Select(x => (int?)x.Id)
            .FirstOrDefaultAsync();

        if (existingShelfId.HasValue)
        {
            return existingShelfId.Value;
        }

        var defaultShelf = new Shelf
        {
            WarehouseId = warehouseId,
            Code = DefaultShelfCode,
            Description = "Sistem tarafindan olusturulan varsayilan raf.",
            IsActive = true,
            CreatedDate = DateTime.UtcNow
        };

        _context.Shelves.Add(defaultShelf);

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            var createdShelfId = await _context.Shelves
                .Where(x => x.WarehouseId == warehouseId && x.Code == DefaultShelfCode)
                .OrderBy(x => x.Id)
                .Select(x => (int?)x.Id)
                .FirstOrDefaultAsync();

            if (createdShelfId.HasValue)
            {
                return createdShelfId.Value;
            }

            throw;
        }

        return defaultShelf.Id;
    }

    private async Task<int?> ResolveOrderShipmentWarehouseIdAsync(int productId, int quantity)
    {
        return await _context.Stocks
            .AsNoTracking()
            .Include(x => x.Warehouse)
            .Where(x =>
                x.ProductId == productId &&
                x.Quantity >= quantity &&
                x.Warehouse.IsActive)
            .OrderByDescending(x => x.Quantity)
            .ThenBy(x => x.WarehouseId)
            .Select(x => (int?)x.WarehouseId)
            .FirstOrDefaultAsync();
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

    private static string? BuildReceiptDedupKey(string? referenceNo, int productId, int warehouseId, StockMovementType movementType)
    {
        var normalizedReferenceNo = string.IsNullOrWhiteSpace(referenceNo) ? null : referenceNo.Trim();
        if (movementType != StockMovementType.In || normalizedReferenceNo is null || !normalizedReferenceNo.StartsWith(PurchaseReceiptPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return $"{normalizedReferenceNo}|{productId}|{warehouseId}|{(int)movementType}";
    }

    private static int BuildAdjustmentWorkflowEntityId(int productId, int warehouseId)
    {
        unchecked
        {
            return (productId * 397) ^ warehouseId;
        }
    }

    private async Task NotifyCriticalStockAsync(Product product, Warehouse warehouse, Stock stock)
    {
        if (product.CriticalStockLevel <= 0 || stock.Quantity > product.CriticalStockLevel)
        {
            return;
        }

        await _notificationService.CreateAsync(new CreateNotificationDto
        {
            Type = NotificationType.CriticalStock,
            Priority = NotificationPriority.Critical,
            Channel = NotificationChannel.InApp,
            Title = $"Kritik stok: {product.Name}",
            Message = $"{product.SKU} urunu {warehouse.Name} deposunda kritik stok seviyesinin altina indi. Mevcut miktar: {stock.Quantity}.",
            EntityType = AuditEntities.Stock,
            EntityId = stock.Id,
            RecipientRoles = [RoleConstants.Admin, RoleConstants.Manager, RoleConstants.Warehouse],
            DeepLink = $"/Stocks/Detail/{stock.Id}"
        });
    }

    private async Task PublishMovementUpdateAsync(Product product, Warehouse warehouse, StockMovement movement, int previousQuantity, int newQuantity, int signedQuantity)
    {
        try
        {
            var trCulture = CultureInfo.GetCultureInfo("tr-TR");
            var todayLabel = movement.MovementDate.ToString("dd MMM", trCulture);
            var currentUserName = _httpContextAccessor.HttpContext?.User?.Identity?.Name ?? "System";
            var currentUserRole = _httpContextAccessor.HttpContext?.User?.FindFirstValue(ClaimTypes.Role) ?? "System";
            var activityMessage = movement.MovementType switch
            {
                StockMovementType.In => $"{movement.Quantity} adet stok girisi yapildi.",
                StockMovementType.Out => $"{movement.Quantity} adet stok cikisi yapildi.",
                StockMovementType.ReturnIn => $"{movement.Quantity} adet iade girisi yapildi.",
                StockMovementType.DamageOut => $"{movement.Quantity} adet hasar cikisi yapildi.",
                StockMovementType.Adjustment => $"Stok {previousQuantity} seviyesinden {newQuantity} seviyesine duzeltildi.",
                _ => "Stok hareketi kaydedildi."
            };

            var chartDeltas = new List<DashboardChartDeltaDto>
            {
                new()
                {
                    ChartKey = "stockMovementInOut",
                    Label = todayLabel,
                    SeriesDeltas =
                    movement.MovementType switch
                    {
                        StockMovementType.In or StockMovementType.ReturnIn =>
                        [
                            new DashboardChartSeriesDeltaDto { SeriesLabel = "Giris", Delta = movement.Quantity }
                        ],
                        StockMovementType.Out or StockMovementType.DamageOut =>
                        [
                            new DashboardChartSeriesDeltaDto { SeriesLabel = "Cikis", Delta = movement.Quantity }
                        ],
                        _ => []
                    }
                },
                new()
                {
                    ChartKey = "warehouseStock",
                    Label = warehouse.Name,
                    SeriesDeltas =
                    [
                        new DashboardChartSeriesDeltaDto { SeriesLabel = "Stok Miktari", Delta = signedQuantity }
                    ]
                }
            };

            var kpis = new List<DashboardKpiDeltaDto>
            {
                new() { Key = "stock-quantity", Delta = signedQuantity }
            };

            if (movement.MovementType is StockMovementType.In or StockMovementType.ReturnIn)
            {
                kpis.Add(new DashboardKpiDeltaDto { Key = "today-stock-in", Delta = movement.Quantity });
            }
            else if (movement.MovementType is StockMovementType.Out or StockMovementType.DamageOut)
            {
                kpis.Add(new DashboardKpiDeltaDto { Key = "today-stock-out", Delta = movement.Quantity });
            }

            if (previousQuantity > product.CriticalStockLevel && newQuantity <= product.CriticalStockLevel)
            {
                kpis.Add(new DashboardKpiDeltaDto { Key = "critical-count", Delta = 1 });
            }
            else if (previousQuantity <= product.CriticalStockLevel && newQuantity > product.CriticalStockLevel)
            {
                kpis.Add(new DashboardKpiDeltaDto { Key = "critical-count", Delta = -1 });
            }

            if (movement.MovementType == StockMovementType.Adjustment)
            {
                kpis.Add(new DashboardKpiDeltaDto { Key = "recent-movements", Delta = 1 });
            }
            else
            {
                kpis.Add(new DashboardKpiDeltaDto { Key = "recent-movements", Delta = 1 });
            }

            await _dashboardBroadcaster.BroadcastAsync(new DashboardLiveUpdateDto
            {
                EventType = "stock-movement",
                KpiDeltas = kpis,
                ChartDeltas = chartDeltas,
                Activities =
                [
                    new AuditActivityDto
                    {
                        EntityName = AuditEntities.StockMovement,
                        EntityId = movement.Id,
                        Action = AuditActions.Create,
                        UserName = currentUserName,
                        Role = currentUserRole,
                        TimestampUtc = DateTime.UtcNow,
                        Success = true,
                        Icon = "bi bi-arrow-left-right",
                        Title = "Yeni stok hareketi",
                        Description = activityMessage,
                        DetailUrl = $"/StockMovements/Detail/{movement.Id}"
                    }
                ]
            });
        }
        catch
        {
        }
    }
}
