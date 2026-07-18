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
using StockPilot.Application.Orders;
using StockPilot.Application.Orders.Dtos;
using StockPilot.Application.Orders.Services;
using StockPilot.Application.StatusHistories.Services;
using StockPilot.Application.StockMovements.Services;
using StockPilot.Domain.Entities;
using StockPilot.Domain.Enums;
using StockPilot.Infrastructure.Persistence;
using StockPilot.Infrastructure.Services.Dashboard;
using StockPilot.Shared.Constants;
using StockPilot.Shared.Models;
using System.Data;

namespace StockPilot.Infrastructure.Services.Orders;

public class OrderService : IOrderService
{
    private readonly AppDbContext _context;
    private readonly IAuditService _auditService;
    private readonly IStockMovementService _stockMovementService;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IDashboardBroadcaster _dashboardBroadcaster;
    private readonly ICacheInvalidationService? _cacheInvalidationService;
    private readonly IStatusHistoryService? _statusHistoryService;

    public OrderService(
        AppDbContext context,
        IStockMovementService stockMovementService,
        IAuditService auditService,
        IHttpContextAccessor httpContextAccessor,
        IDashboardBroadcaster dashboardBroadcaster,
        IStatusHistoryService? statusHistoryService = null,
        ICacheInvalidationService? cacheInvalidationService = null)
    {
        _context = context;
        _stockMovementService = stockMovementService;
        _auditService = auditService;
        _httpContextAccessor = httpContextAccessor;
        _dashboardBroadcaster = dashboardBroadcaster;
        _statusHistoryService = statusHistoryService;
        _cacheInvalidationService = cacheInvalidationService;
    }

    public OrderService(
        AppDbContext context,
        IStockMovementService stockMovementService,
        IAuditService auditService,
        IStatusHistoryService? statusHistoryService = null)
        : this(context, stockMovementService, auditService, new HttpContextAccessor(), NullDashboardBroadcaster.Instance, statusHistoryService)
    {
    }

    public async Task<PagedResult<OrderListDto>> GetPagedAsync(OrderFilterDto filter)
    {
        var page = filter.Page <= 0 ? 1 : filter.Page;
        var pageSize = filter.PageSize <= 0 ? 10 : filter.PageSize;

        var query = _context.Orders
            .AsNoTracking()
            .Include(x => x.Customer)
            .Include(x => x.OrderItems)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var searchTerm = filter.SearchTerm.Trim();
            query = query.Where(x =>
                x.OrderNumber.Contains(searchTerm) ||
                x.Customer.FullName.Contains(searchTerm));
        }

        if (!string.IsNullOrWhiteSpace(filter.Status))
        {
            var status = OrderStatusWorkflow.ParseCode(filter.Status.Trim());
            if (status.HasValue)
            {
                if (status.Value == OrderStatus.New)
                {
                    query = query.Where(x => x.Status == OrderStatus.New || (int)x.Status == 0);
                }
                else
                {
                    query = query.Where(x => x.Status == status.Value);
                }
            }
        }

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

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderByDescending(x => x.CreatedDate)
            .ThenByDescending(x => x.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new OrderListDto
            {
                Id = x.Id,
                OrderNo = x.OrderNumber,
                CustomerName = x.Customer.FullName,
                Status = OrderStatusWorkflow.GetCode(x.Status),
                StatusDisplayName = OrderStatusWorkflow.GetDisplayName(x.Status),
                ItemCount = x.OrderItems.Count,
                TotalAmount = x.TotalAmount,
                CreatedDate = x.CreatedDate
            })
            .ToListAsync();

        return new PagedResult<OrderListDto>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = totalCount == 0 ? 1 : (int)Math.Ceiling(totalCount / (double)pageSize)
        };
    }

    public async Task<OperationResult> CreateAsync(CreateOrderDto dto)
    {
        var customerName = dto.CustomerName?.Trim();
        if (string.IsNullOrWhiteSpace(customerName))
        {
            return OperationResult.Failure("Siparis olusturulamadi.", "Musteri adi zorunludur.");
        }

        if (dto.OrderItems is null || dto.OrderItems.Count == 0)
        {
            return OperationResult.Failure("Siparis olusturulamadi.", "Sipariste en az 1 urun olmalidir.");
        }

        var validItems = dto.OrderItems
            .Where(x => x.ProductId > 0 || x.Quantity > 0 || x.UnitPrice > 0)
            .ToList();

        if (validItems.Count == 0)
        {
            return OperationResult.Failure("Siparis olusturulamadi.", "Sipariste en az 1 urun olmalidir.");
        }

        foreach (var item in validItems)
        {
            if (item.ProductId <= 0)
            {
                return OperationResult.Failure("Siparis olusturulamadi.", "Urun secimi zorunludur.");
            }

            if (item.Quantity <= 0)
            {
                return OperationResult.Failure("Siparis olusturulamadi.", "Miktar 0'dan buyuk olmalidir.");
            }

            if (item.UnitPrice < 0)
            {
                return OperationResult.Failure("Siparis olusturulamadi.", "Birim fiyat 0 veya daha buyuk olmalidir.");
            }
        }

        var productIds = validItems.Select(x => x.ProductId).Distinct().ToList();
        var products = await _context.Products
            .AsNoTracking()
            .Where(x => productIds.Contains(x.Id) && x.IsActive)
            .ToDictionaryAsync(x => x.Id);

        if (products.Count != productIds.Count)
        {
            return OperationResult.Failure("Siparis olusturulamadi.", "Secilen urunlerden biri bulunamadi veya aktif degil.");
        }

        var lineItems = validItems
            .Select(item =>
            {
                var product = products[item.ProductId];
                return new OrderItem
                {
                    ProductId = item.ProductId,
                    Quantity = item.Quantity,
                    UnitPrice = item.UnitPrice,
                    VatRate = product.VatRate,
                    LineTotal = item.UnitPrice * item.Quantity,
                    CreatedDate = DateTime.UtcNow
                };
            })
            .ToList();

        var totalAmount = lineItems.Sum(x => x.LineTotal);

        for (var attempt = 0; attempt < 10; attempt++)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);

            try
            {
                var customer = await GetOrCreateCustomerAsync(customerName);
                var orderNumber = await GenerateOrderNumberAsync(DateTime.UtcNow.Year);

                var order = new Order
                {
                    OrderNumber = orderNumber,
                    Customer = customer,
                    OrderDate = DateTime.UtcNow,
                    Status = OrderStatus.New,
                    TotalAmount = totalAmount,
                    Note = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim(),
                    CreatedDate = DateTime.UtcNow,
                    OrderItems = lineItems.Select(item => new OrderItem
                    {
                        ProductId = item.ProductId,
                        Quantity = item.Quantity,
                        UnitPrice = item.UnitPrice,
                        VatRate = item.VatRate,
                        LineTotal = item.LineTotal,
                        CreatedDate = item.CreatedDate
                    }).ToList()
                };

                _context.Orders.Add(order);
                await _context.SaveChangesAsync();
                await _auditService.WriteAsync(new AuditWriteDto
                {
                    EntityName = AuditEntities.Order,
                    EntityId = order.Id,
                    Action = AuditActions.Create,
                    NewValues = BuildOrderSnapshot(order),
                    AdditionalData = BuildOrderMetadata(order, validItems.Count)
                });
                await transaction.CommitAsync();
                await PublishCreateUpdateAsync(order, totalAmount);
                if (_cacheInvalidationService is not null)
                {
                    await _cacheInvalidationService.InvalidateOrdersAsync();
                    await _cacheInvalidationService.InvalidateDashboardAsync();
                    await _cacheInvalidationService.InvalidateReportsAsync();
                    await _cacheInvalidationService.InvalidateForecastsAsync();
                }

                return OperationResult.Success($"Siparis {orderNumber} basariyla olusturuldu.");
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                _context.ChangeTracker.Clear();

                if (!IsRetryableOrderCreationException(ex))
                {
                    throw;
                }

                if (attempt == 9)
                {
                    return OperationResult.Failure("Siparis olusturulamadi.", "Siparis numarasi olusturulurken bir cakisma olustu.");
                }

                await Task.Delay(25 * (attempt + 1));
            }
        }

        return OperationResult.Failure("Siparis olusturulamadi.", "Siparis numarasi olusturulamadi.");
    }

    public async Task<OrderDetailDto?> GetDetailAsync(int id)
    {
        var detail = await _context.Orders
            .AsNoTracking()
            .Include(x => x.Customer)
            .Include(x => x.OrderItems)
                .ThenInclude(x => x.Product)
            .Where(x => x.Id == id)
            .Select(x => new OrderDetailDto
            {
                Id = x.Id,
                RowVersion = x.RowVersion,
                OrderNo = x.OrderNumber,
                CustomerName = x.Customer.FullName,
                Description = x.Note,
                Status = OrderStatusWorkflow.GetCode(x.Status),
                StatusDisplayName = OrderStatusWorkflow.GetDisplayName(x.Status),
                CreatedDate = x.CreatedDate,
                UpdatedDate = x.UpdatedDate,
                TotalAmount = x.TotalAmount,
                Items = x.OrderItems
                    .OrderBy(i => i.Id)
                    .Select(i => new OrderItemDto
                    {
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
                : await _statusHistoryService.GetOrderTimelineAsync(id);
        }

        return detail;
    }

    public async Task<UpdateOrderDto?> GetForUpdateAsync(int id)
    {
        var order = await _context.Orders
            .AsNoTracking()
            .Include(x => x.Customer)
            .Include(x => x.OrderItems)
                .ThenInclude(x => x.Product)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (order is null || !OrderStatusWorkflow.CanEdit(order.Status))
        {
            return null;
        }

        return new UpdateOrderDto
        {
            Id = order.Id,
            RowVersion = order.RowVersion,
            CustomerName = order.Customer.FullName,
            Description = order.Note,
            Items = order.OrderItems
                .OrderBy(x => x.Id)
                .Select(x => new UpdateOrderItemDto
                {
                    Id = x.Id,
                    ProductId = x.ProductId,
                    Quantity = x.Quantity,
                    UnitPrice = x.UnitPrice,
                    ProductDisplayName = $"{x.Product.SKU} - {x.Product.Name}",
                    IsProductSelectable = x.Product.IsActive && !x.Product.IsDeleted
                })
                .ToList()
        };
    }

    public async Task<OperationResult> UpdateAsync(UpdateOrderDto dto)
    {
        var customerName = dto.CustomerName?.Trim();
        if (string.IsNullOrWhiteSpace(customerName))
        {
            return OperationResult.Failure("Siparis guncellenemedi.", "Musteri adi zorunludur.");
        }

        dto.Items ??= [];
        var validItems = dto.Items
            .Where(x => x.ProductId > 0 || x.Quantity > 0 || x.UnitPrice > 0 || x.Id.HasValue)
            .ToList();

        if (validItems.Count == 0)
        {
            return OperationResult.Failure("Siparis guncellenemedi.", "Sipariste en az 1 urun olmalidir.");
        }

        foreach (var item in validItems)
        {
            if (item.ProductId <= 0)
            {
                return OperationResult.Failure("Siparis guncellenemedi.", "Urun secimi zorunludur.");
            }

            if (item.Quantity <= 0)
            {
                return OperationResult.Failure("Siparis guncellenemedi.", "Miktar 0'dan buyuk olmalidir.");
            }

            if (item.UnitPrice < 0)
            {
                return OperationResult.Failure("Siparis guncellenemedi.", "Birim fiyat 0 veya daha buyuk olmalidir.");
            }
        }

        if (validItems.GroupBy(x => x.ProductId).Any(x => x.Count() > 1))
        {
            return OperationResult.Failure("Siparis guncellenemedi.", "Ayni urun sipariste birden fazla kez eklenemez.");
        }

        var selectedProductIds = validItems.Select(x => x.ProductId).Distinct().ToList();
        var products = await _context.Products
            .AsNoTracking()
            .Where(x => selectedProductIds.Contains(x.Id) && x.IsActive)
            .ToDictionaryAsync(x => x.Id);

        if (products.Count != selectedProductIds.Count)
        {
            return OperationResult.Failure("Siparis guncellenemedi.", "Secilen urunlerden biri bulunamadi veya aktif degil.");
        }

        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        try
        {
            var order = await _context.Orders
                .Include(x => x.Customer)
                .Include(x => x.OrderItems)
                .FirstOrDefaultAsync(x => x.Id == dto.Id);

            if (order is null)
            {
                return OperationResult.Failure("Siparis guncellenemedi.", "Siparis bulunamadi.");
            }

            if (!OrderStatusWorkflow.CanEdit(order.Status))
            {
                return OperationResult.Failure("Siparis guncellenemedi.", "Sadece taslak siparisler duzenlenebilir.");
            }

            var oldValues = BuildOrderSnapshot(order);
            order.Customer = await GetOrCreateCustomerAsync(customerName);
            order.Note = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim();
            order.UpdatedDate = DateTime.UtcNow;

            var existingItemsById = order.OrderItems.ToDictionary(x => x.Id);
            var incomingItemIds = validItems.Where(x => x.Id.HasValue).Select(x => x.Id!.Value).ToHashSet();

            foreach (var existingItem in order.OrderItems.ToList())
            {
                if (!incomingItemIds.Contains(existingItem.Id))
                {
                    _context.OrderItems.Remove(existingItem);
                }
            }

            foreach (var itemDto in validItems)
            {
                var product = products[itemDto.ProductId];
                if (itemDto.Id.HasValue && existingItemsById.TryGetValue(itemDto.Id.Value, out var existingItem))
                {
                    existingItem.ProductId = itemDto.ProductId;
                    existingItem.Quantity = itemDto.Quantity;
                    existingItem.UnitPrice = itemDto.UnitPrice;
                    existingItem.VatRate = product.VatRate;
                    existingItem.LineTotal = itemDto.Quantity * itemDto.UnitPrice;
                    existingItem.UpdatedDate = DateTime.UtcNow;
                }
                else
                {
                    order.OrderItems.Add(new OrderItem
                    {
                        ProductId = itemDto.ProductId,
                        Quantity = itemDto.Quantity,
                        UnitPrice = itemDto.UnitPrice,
                        VatRate = product.VatRate,
                        LineTotal = itemDto.Quantity * itemDto.UnitPrice,
                        CreatedDate = DateTime.UtcNow
                    });
                }
            }

            order.TotalAmount = order.OrderItems.Sum(x => x.LineTotal);
            if (dto.RowVersion is { Length: > 0 })
            {
                _context.Entry(order).Property(x => x.RowVersion).OriginalValue = dto.RowVersion;
            }

            await _context.SaveChangesAsync();
            await _auditService.WriteAsync(new AuditWriteDto
            {
                EntityName = AuditEntities.Order,
                EntityId = order.Id,
                Action = AuditActions.Update,
                OldValues = oldValues,
                NewValues = BuildOrderSnapshot(order),
                AdditionalData = BuildOrderMetadata(order, order.OrderItems.Count)
            });
            await transaction.CommitAsync();
            if (_cacheInvalidationService is not null)
            {
                await _cacheInvalidationService.InvalidateOrdersAsync();
                await _cacheInvalidationService.InvalidateDashboardAsync();
                await _cacheInvalidationService.InvalidateReportsAsync();
                await _cacheInvalidationService.InvalidateForecastsAsync();
            }

            return OperationResult.Success("Siparis basariyla guncellendi.");
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync();
            _context.ChangeTracker.Clear();
            return OperationResult.Failure(
                "Siparis guncellenemedi.",
                "Bu kayit baska bir kullanici tarafindan guncellendi. Sayfayi yenileyip tekrar deneyin.");
        }
        catch
        {
            await transaction.RollbackAsync();
            _context.ChangeTracker.Clear();
            throw;
        }
    }

    public async Task<IReadOnlyList<OrderStatusTransitionDto>> GetAllowedStatusTransitionsAsync(int id)
    {
        var status = await _context.Orders
            .AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => (OrderStatus?)x.Status)
            .FirstOrDefaultAsync();

        return status.HasValue
            ? OrderStatusWorkflow.BuildTransitionDtos(status.Value)
            : [];
    }

    public async Task<OperationResult> ChangeStatusAsync(ChangeOrderStatusDto dto)
    {
        var newStatus = OrderStatusWorkflow.ParseCode(dto.NewStatus);
        if (!newStatus.HasValue || newStatus.Value == OrderStatus.Returned)
        {
            return OperationResult.Failure("Bu siparis icin secilen durum gecisine izin verilmiyor.");
        }

        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        try
        {
            var order = await _context.Orders
                .Include(x => x.OrderItems)
                .FirstOrDefaultAsync(x => x.Id == dto.OrderId);
            if (order is null)
            {
                return OperationResult.Failure("Siparis durumu guncellenemedi.", "Siparis bulunamadi.");
            }

            var currentStatus = OrderStatusWorkflow.Normalize(order.Status);
            if (!OrderStatusWorkflow.IsTransitionAllowed(currentStatus, newStatus.Value))
            {
                return OperationResult.Failure("Bu siparis icin secilen durum gecisine izin verilmiyor.");
            }

            if (newStatus.Value == OrderStatus.Shipped)
            {
                foreach (var item in order.OrderItems)
                {
                    var movementResult = await _stockMovementService.CreateOrderShipmentAsync(
                        order.OrderNumber,
                        item.ProductId,
                        item.Quantity,
                        DateTime.UtcNow);

                    if (!movementResult.Succeeded)
                    {
                        await transaction.RollbackAsync();
                        _context.ChangeTracker.Clear();

                        if (movementResult.Message.Contains("Yetersiz stok", StringComparison.OrdinalIgnoreCase) ||
                            movementResult.Errors.Any(x => x.Contains("Yetersiz stok", StringComparison.OrdinalIgnoreCase)))
                        {
                            return OperationResult.Failure("Yetersiz stok");
                        }

                        return OperationResult.Failure(
                            string.IsNullOrWhiteSpace(movementResult.Message)
                                ? "Siparis durumu guncellenemedi."
                                : movementResult.Message,
                            movementResult.Errors.ToArray());
                    }
                }
            }

            var oldValues = new
            {
                Status = OrderStatusWorkflow.GetCode(currentStatus),
                Note = order.Note
            };

            if (dto.RowVersion is { Length: > 0 })
            {
                _context.Entry(order).Property(x => x.RowVersion).OriginalValue = dto.RowVersion;
            }
            order.Status = newStatus.Value;
            order.UpdatedDate = DateTime.UtcNow;

            if (!string.IsNullOrWhiteSpace(dto.Note))
            {
                order.Note = dto.Note.Trim();
            }

            if (_statusHistoryService is not null)
            {
                await _statusHistoryService.RecordOrderStatusChangeAsync(
                    order.Id,
                    currentStatus,
                    newStatus.Value,
                    dto.Note);
            }

            await _context.SaveChangesAsync();
            await _auditService.WriteAsync(new AuditWriteDto
            {
                EntityName = AuditEntities.Order,
                EntityId = order.Id,
                Action = AuditActions.StatusChange,
                OldValues = oldValues,
                NewValues = new
                {
                    Status = OrderStatusWorkflow.GetCode(order.Status),
                    Note = order.Note
                },
                AdditionalData = new
                {
                    order.OrderNumber,
                    PreviousStatus = OrderStatusWorkflow.GetDisplayName(currentStatus),
                    NewStatus = OrderStatusWorkflow.GetDisplayName(newStatus.Value),
                    order.TotalAmount
                }
            });
            await transaction.CommitAsync();
            await PublishStatusUpdateAsync(order, currentStatus, newStatus.Value);
            if (_cacheInvalidationService is not null)
            {
                await _cacheInvalidationService.InvalidateOrdersAsync();
                await _cacheInvalidationService.InvalidateDashboardAsync();
                await _cacheInvalidationService.InvalidateReportsAsync();
                await _cacheInvalidationService.InvalidateForecastsAsync();
            }

            return OperationResult.Success(
                $"Siparis durumu {OrderStatusWorkflow.GetDisplayName(currentStatus)} durumundan {OrderStatusWorkflow.GetDisplayName(newStatus.Value)} durumuna guncellendi.");
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync();
            _context.ChangeTracker.Clear();
            return OperationResult.Failure(
                "Siparis durumu guncellenemedi.",
                "Bu kayit baska bir kullanici tarafindan guncellendi. Sayfayi yenileyip tekrar deneyin.");
        }
        catch
        {
            await transaction.RollbackAsync();
            _context.ChangeTracker.Clear();
            throw;
        }
    }

    private async Task<Customer> GetOrCreateCustomerAsync(string customerName)
    {
        var customer = await _context.Customers
            .FirstOrDefaultAsync(x => x.FullName.ToLower() == customerName.ToLower());

        if (customer is not null)
        {
            return customer;
        }

        customer = new Customer
        {
            FullName = customerName,
            CreatedDate = DateTime.UtcNow
        };

        _context.Customers.Add(customer);
        return customer;
    }

    private async Task<string> GenerateOrderNumberAsync(int year)
    {
        var yearPrefix = $"SO-{year}-";
        var lastOrderNumber = await _context.Orders
            .AsNoTracking()
            .Where(x => x.OrderNumber.StartsWith(yearPrefix))
            .OrderByDescending(x => x.OrderNumber)
            .Select(x => x.OrderNumber)
            .FirstOrDefaultAsync();

        var nextSequence = 1;
        if (!string.IsNullOrWhiteSpace(lastOrderNumber))
        {
            var sequencePart = lastOrderNumber[(yearPrefix.Length)..];
            if (int.TryParse(sequencePart, out var parsedSequence))
            {
                nextSequence = parsedSequence + 1;
            }
        }

        return $"{yearPrefix}{nextSequence:000000}";
    }

    private static bool IsRetryableOrderCreationException(Exception exception)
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

    private static object BuildOrderSnapshot(Order order)
    {
        return new
        {
            order.OrderNumber,
            CustomerName = order.Customer?.FullName,
            Status = OrderStatusWorkflow.GetCode(order.Status),
            order.TotalAmount,
            order.Note,
            ItemCount = order.OrderItems?.Count ?? 0,
            order.UpdatedDate
        };
    }

    private static object BuildOrderMetadata(Order order, int itemCount)
    {
        return new
        {
            order.OrderNumber,
            CustomerName = order.Customer?.FullName,
            Status = OrderStatusWorkflow.GetDisplayName(order.Status),
            itemCount,
            order.TotalAmount,
            OrderId = order.Id
        };
    }

    private async Task PublishCreateUpdateAsync(Order order, decimal totalAmount)
    {
        try
        {
            var trCulture = CultureInfo.GetCultureInfo("tr-TR");
            var todayLabel = DateTime.UtcNow.ToString("dd MMM", trCulture);
            var monthLabel = DateTime.UtcNow.ToString("MMM yyyy", trCulture);
            var productIds = order.OrderItems.Select(x => x.ProductId).Distinct().ToList();
            var products = await _context.Products
                .AsNoTracking()
                .Where(x => productIds.Contains(x.Id))
                .Select(x => new { x.Id, x.SKU, x.Name })
                .ToDictionaryAsync(x => x.Id);

            await _dashboardBroadcaster.BroadcastAsync(new DashboardLiveUpdateDto
            {
                EventType = "order-created",
                KpiDeltas =
                [
                    new DashboardKpiDeltaDto { Key = "today-orders", Delta = 1 },
                    new DashboardKpiDeltaDto { Key = "open-orders", Delta = 1 },
                    new DashboardKpiDeltaDto { Key = "monthly-revenue", Delta = totalAmount, ValueKind = "currency", CurrencyCode = "TRY" },
                    new DashboardKpiDeltaDto { Key = "order-count", Delta = 1 }
                ],
                ChartDeltas =
                [
                    new DashboardChartDeltaDto
                    {
                        ChartKey = "salesTrend30Days",
                        Label = todayLabel,
                        SeriesDeltas =
                        [
                            new DashboardChartSeriesDeltaDto { SeriesLabel = "Siparis Sayisi", Delta = 1 },
                            new DashboardChartSeriesDeltaDto { SeriesLabel = "Toplam Tutar", Delta = totalAmount }
                        ]
                    },
                    new DashboardChartDeltaDto
                    {
                        ChartKey = "salesTrend12Months",
                        Label = monthLabel,
                        SeriesDeltas =
                        [
                            new DashboardChartSeriesDeltaDto { SeriesLabel = "Aylik Ciro", Delta = totalAmount }
                        ]
                    },
                    new DashboardChartDeltaDto
                    {
                        ChartKey = "topProducts",
                        Label = string.Empty,
                        SeriesDeltas = order.OrderItems
                            .GroupBy(x => x.ProductId)
                            .Select(x => new DashboardChartSeriesDeltaDto
                            {
                                SeriesLabel = products.TryGetValue(x.Key, out var product) ? $"{product.SKU} - {product.Name}" : $"Urun #{x.Key}",
                                Delta = x.Sum(i => (decimal)i.Quantity)
                            })
                            .ToList()
                    },
                    new DashboardChartDeltaDto
                    {
                        ChartKey = "orderStatusDistribution",
                        Label = OrderStatusWorkflow.GetDisplayName(OrderStatus.New),
                        SeriesDeltas =
                        [
                            new DashboardChartSeriesDeltaDto { SeriesLabel = "Siparis Sayisi", Delta = 1 }
                        ]
                    }
                ],
                Activities =
                [
                    new AuditActivityDto
                    {
                        EntityName = AuditEntities.Order,
                        EntityId = order.Id,
                        Action = AuditActions.Create,
                        UserName = GetCurrentUserName(),
                        Role = GetCurrentUserRole(),
                        TimestampUtc = DateTime.UtcNow,
                        Success = true,
                        Icon = "bi bi-bag-check",
                        Title = "Yeni satis olusturuldu",
                        Description = $"{order.OrderNumber} siparisi {order.Customer?.FullName ?? "kullanici"} icin olusturuldu.",
                        DetailUrl = $"/Orders/Detail/{order.Id}"
                    }
                ]
            });
        }
        catch
        {
        }
    }

    private async Task PublishStatusUpdateAsync(Order order, OrderStatus previousStatus, OrderStatus newStatus)
    {
        try
        {
            var openDelta = (IsOpenStatus(previousStatus) ? -1 : 0) + (IsOpenStatus(newStatus) ? 1 : 0);
            var shippedDelta = (previousStatus == OrderStatus.Shipped ? -1 : 0) + (newStatus == OrderStatus.Shipped ? 1 : 0);
            var deliveredDelta = (previousStatus == OrderStatus.Delivered ? -1 : 0) + (newStatus == OrderStatus.Delivered ? 1 : 0);

            await _dashboardBroadcaster.BroadcastAsync(new DashboardLiveUpdateDto
            {
                EventType = "order-status-changed",
                KpiDeltas =
                [
                    new DashboardKpiDeltaDto { Key = "open-orders", Delta = openDelta },
                    new DashboardKpiDeltaDto { Key = "shipped-orders", Delta = shippedDelta },
                    new DashboardKpiDeltaDto { Key = "delivered-orders", Delta = deliveredDelta }
                ],
                ChartDeltas =
                [
                    new DashboardChartDeltaDto
                    {
                        ChartKey = "orderStatusDistribution",
                        Label = OrderStatusWorkflow.GetDisplayName(previousStatus),
                        SeriesDeltas = [ new DashboardChartSeriesDeltaDto { SeriesLabel = "Siparis Sayisi", Delta = -1 } ]
                    },
                    new DashboardChartDeltaDto
                    {
                        ChartKey = "orderStatusDistribution",
                        Label = OrderStatusWorkflow.GetDisplayName(newStatus),
                        SeriesDeltas = [ new DashboardChartSeriesDeltaDto { SeriesLabel = "Siparis Sayisi", Delta = 1 } ]
                    }
                ],
                Activities =
                [
                    new AuditActivityDto
                    {
                        EntityName = AuditEntities.Order,
                        EntityId = order.Id,
                        Action = AuditActions.StatusChange,
                        UserName = GetCurrentUserName(),
                        Role = GetCurrentUserRole(),
                        TimestampUtc = DateTime.UtcNow,
                        Success = true,
                        Icon = "bi bi-arrow-repeat",
                        Title = "Siparis durumu guncellendi",
                        Description = $"{order.OrderNumber} siparisi {OrderStatusWorkflow.GetDisplayName(previousStatus)} durumundan {OrderStatusWorkflow.GetDisplayName(newStatus)} durumuna guncellendi.",
                        DetailUrl = $"/Orders/Detail/{order.Id}"
                    }
                ]
            });
        }
        catch
        {
        }
    }

    private static bool IsOpenStatus(OrderStatus status)
    {
        return status is OrderStatus.New or OrderStatus.Preparing or OrderStatus.Packed or OrderStatus.Shipped;
    }

    private string GetCurrentUserName()
    {
        return _httpContextAccessor.HttpContext?.User?.Identity?.Name ?? "System";
    }

    private string GetCurrentUserRole()
    {
        return _httpContextAccessor.HttpContext?.User?.FindFirstValue(ClaimTypes.Role) ?? "System";
    }
}
