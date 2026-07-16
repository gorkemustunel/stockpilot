using System.Globalization;
using Microsoft.EntityFrameworkCore;
using StockPilot.Application.Audits.Services;
using StockPilot.Application.Dashboard;
using StockPilot.Application.Dashboard.Services;
using StockPilot.Application.Notifications.Services;
using StockPilot.Application.Notifications.Dtos;
using StockPilot.Application.Workflows.Services;
using StockPilot.Application.Orders;
using StockPilot.Application.Returns;
using StockPilot.Domain.Enums;
using StockPilot.Infrastructure.Persistence;
using StockPilot.Shared.Constants;

namespace StockPilot.Infrastructure.Services.Dashboard;

public class DashboardService : IDashboardService
{
    private static readonly CultureInfo TrCulture = CultureInfo.GetCultureInfo("tr-TR");
    private readonly IAuditService _auditService;
    private readonly AppDbContext _context;
    private readonly INotificationService _notificationService;
    private readonly IWorkflowService _workflowService;

    public DashboardService(AppDbContext context, IAuditService auditService, IWorkflowService workflowService, INotificationService notificationService)
    {
        _context = context;
        _auditService = auditService;
        _workflowService = workflowService;
        _notificationService = notificationService;
    }

    public async Task<DashboardSummaryDto> GetDashboardAsync(
        int userId,
        string fullName,
        string roleName,
        CancellationToken cancellationToken = default)
    {
        _ = userId;

        var nowUtc = DateTime.UtcNow;
        var todayStart = nowUtc.Date;
        var todayEnd = todayStart.AddDays(1);
        var monthStart = new DateTime(nowUtc.Year, nowUtc.Month, 1);
        var monthEnd = monthStart.AddMonths(1);
        var last30Start = todayStart.AddDays(-29);
        var trendStart = todayStart.AddDays(-13);
        var trendEnd = todayEnd;

        var roleConfig = GetRoleConfig(roleName, fullName);

        var totalActiveProducts = await _context.Products
            .AsNoTracking()
            .CountAsync(x => x.IsActive, cancellationToken);

        var totalStockQuantity = await _context.Stocks
            .AsNoTracking()
            .SumAsync(x => (int?)x.Quantity, cancellationToken) ?? 0;

        var criticalStockCount = await _context.Stocks
            .AsNoTracking()
            .Where(x => x.Quantity <= x.Product.CriticalStockLevel)
            .CountAsync(cancellationToken);

        var todayOrderCount = await _context.Orders
            .AsNoTracking()
            .CountAsync(x => x.OrderDate >= todayStart && x.OrderDate < todayEnd, cancellationToken);

        var openOrderCount = await _context.Orders
            .AsNoTracking()
            .CountAsync(x => x.Status == OrderStatus.New ||
                             x.Status == OrderStatus.Preparing ||
                             x.Status == OrderStatus.Packed ||
                             x.Status == OrderStatus.Shipped,
                cancellationToken);

        var pendingReturnCount = await _context.ReturnHeaders
            .AsNoTracking()
            .CountAsync(x => x.Status == ReturnStatus.Pending || x.Status == ReturnStatus.Approved, cancellationToken);

        var monthlyRevenue = await _context.Orders
            .AsNoTracking()
            .Where(x => x.CreatedDate >= monthStart &&
                        x.CreatedDate < monthEnd &&
                        x.Status != OrderStatus.Cancelled)
            .SumAsync(x => (decimal?)x.TotalAmount, cancellationToken) ?? 0m;

        var activeWarehouseCount = await _context.Warehouses
            .AsNoTracking()
            .CountAsync(x => x.IsActive, cancellationToken);

        var last30DayMovementCount = await _context.StockMovements
            .AsNoTracking()
            .CountAsync(x => x.MovementDate >= last30Start && x.MovementDate < todayEnd, cancellationToken);

        var todayShipmentCount = await _context.Orders
            .AsNoTracking()
            .CountAsync(x => x.Status == OrderStatus.Shipped &&
                             x.UpdatedDate.HasValue &&
                             x.UpdatedDate.Value >= todayStart &&
                             x.UpdatedDate.Value < todayEnd,
                cancellationToken);

        var last30DayReturnCount = await _context.ReturnHeaders
            .AsNoTracking()
            .CountAsync(x => x.CreatedDate >= last30Start && x.CreatedDate < todayEnd, cancellationToken);

        var todayStockInQuantity = await _context.StockMovements
            .AsNoTracking()
            .Where(x => x.MovementDate >= todayStart &&
                        x.MovementDate < todayEnd &&
                        (x.MovementType == StockMovementType.In || x.MovementType == StockMovementType.ReturnIn))
            .SumAsync(x => (int?)x.Quantity, cancellationToken) ?? 0;

        var todayStockOutQuantity = await _context.StockMovements
            .AsNoTracking()
            .Where(x => x.MovementDate >= todayStart &&
                        x.MovementDate < todayEnd &&
                        (x.MovementType == StockMovementType.Out || x.MovementType == StockMovementType.DamageOut))
            .SumAsync(x => (int?)x.Quantity, cancellationToken) ?? 0;

        var packedOrderCount = await _context.Orders
            .AsNoTracking()
            .CountAsync(x => x.Status == OrderStatus.Packed, cancellationToken);

        var approvedReturnCount = await _context.ReturnHeaders
            .AsNoTracking()
            .CountAsync(x => x.Status == ReturnStatus.Approved, cancellationToken);

        var deliveredOrderCount = await _context.Orders
            .AsNoTracking()
            .CountAsync(x => x.Status == OrderStatus.Delivered, cancellationToken);

        var shippedOrderCount = await _context.Orders
            .AsNoTracking()
            .CountAsync(x => x.Status == OrderStatus.Shipped, cancellationToken);

        var todayRevenue = await _context.Orders
            .AsNoTracking()
            .Where(x => x.CreatedDate >= todayStart &&
                        x.CreatedDate < todayEnd &&
                        x.Status != OrderStatus.Cancelled)
            .SumAsync(x => (decimal?)x.TotalAmount, cancellationToken) ?? 0m;

        var deliveredRevenue = await _context.Orders
            .AsNoTracking()
            .Where(x => x.Status == OrderStatus.Delivered)
            .SumAsync(x => (decimal?)x.TotalAmount, cancellationToken) ?? 0m;

        var cancelledRevenue = await _context.Orders
            .AsNoTracking()
            .Where(x => x.Status == OrderStatus.Cancelled)
            .SumAsync(x => (decimal?)x.TotalAmount, cancellationToken) ?? 0m;

        var returnedQuantity = await _context.ReturnItems
            .AsNoTracking()
            .Where(x => x.ReturnHeader.Status != ReturnStatus.Rejected)
            .SumAsync(x => (int?)x.Quantity, cancellationToken) ?? 0;

        var addedToStockQuantity = await _context.ReturnItems
            .AsNoTracking()
            .Where(x => x.ReturnHeader.Status == ReturnStatus.AddedToStock)
            .SumAsync(x => (int?)x.Quantity, cancellationToken) ?? 0;

        var orderCount = await _context.Orders
            .AsNoTracking()
            .CountAsync(cancellationToken);

        var recentOrders = await BuildRecentOrdersAsync(roleName, cancellationToken);
        var recentStockMovements = await BuildRecentStockMovementsAsync(roleName, cancellationToken);
        var criticalStocks = await BuildCriticalStocksAsync(roleName, cancellationToken);
        var orderTrend = await BuildOrderTrendAsync(trendStart, trendEnd, cancellationToken);
        var stockTrend = await BuildStockMovementTrendAsync(trendStart, trendEnd, cancellationToken);
        var auditOverview = roleName == RoleConstants.Admin
            ? await _auditService.GetOverviewAsync(cancellationToken)
            : null;
        var recentActivities = roleName == RoleConstants.Admin
            ? await _auditService.GetRecentActivitiesAsync(8, cancellationToken)
            : [];
        var workflowOverview = await _workflowService.GetOverviewAsync(cancellationToken);
        var notificationStats = await _notificationService.GetStatsAsync(userId, roleName, cancellationToken);

        return new DashboardSummaryDto
        {
            FullName = fullName,
            RoleName = roleName,
            Title = roleConfig.Title,
            Description = roleConfig.Description,
            Kpis = roleName switch
            {
                RoleConstants.Admin =>
                [
                    CreateCountKpi("active-products", "Toplam Aktif Urun", totalActiveProducts, "bi bi-box-seam", "Aktif urun katalogu", "Products", "Index"),
                    CreateCountKpi("stock-quantity", "Toplam Stok Miktari", totalStockQuantity, "bi bi-boxes", "Tum depolardaki toplam miktar", "Stocks", "Index"),
                    CreateCountKpi("critical-count", "Kritik Stok Sayisi", criticalStockCount, "bi bi-exclamation-triangle", "Esik altinda kalan stok kayitlari", "Stocks", "Index"),
                    CreateCountKpi("today-orders", "Bugunku Siparis", todayOrderCount, "bi bi-bag-check", "Bugun acilan siparis sayisi", "Orders", "Index"),
                    CreateCountKpi("pending-returns", "Bekleyen Iade", pendingReturnCount, "bi bi-arrow-counterclockwise", "Beklemede ve onayli iadeler", "Returns", "Index"),
                    CreateMoneyKpi("monthly-revenue", "Bu Ayin Cirosu", monthlyRevenue, "bi bi-cash-stack", "Iptal edilmeyen aylik siparis toplami", "Orders", "Index"),
                    CreateCountKpi("active-warehouses", "Aktif Depo Sayisi", activeWarehouseCount, "bi bi-building", "Operasyonda kullanilan depolar", "Warehouses", "Index"),
                    CreateCountKpi("recent-movements", "Son 30 Gun Stok Hareketi", last30DayMovementCount, "bi bi-arrow-left-right", "Son 30 gundeki stok hareket kayitlari", "StockMovements", "Index")
                ],
                RoleConstants.Manager =>
                [
                    CreateCountKpi("active-products", "Aktif Urun", totalActiveProducts, "bi bi-box-seam", "Operasyonda kullanilan urunler", "Products", "Index"),
                    CreateCountKpi("critical-count", "Kritik Stok", criticalStockCount, "bi bi-exclamation-triangle", "Mudahale bekleyen kritik stoklar", "Stocks", "Index"),
                    CreateCountKpi("open-orders", "Acik Siparis", openOrderCount, "bi bi-hourglass-split", "Hazirlama ve sevkiyat surecindeki siparisler", "Orders", "Index"),
                    CreateCountKpi("pending-returns", "Bekleyen Iade", pendingReturnCount, "bi bi-arrow-repeat", "Beklemede ve onayli iadeler", "Returns", "Index"),
                    CreateMoneyKpi("monthly-revenue", "Bu Ayin Cirosu", monthlyRevenue, "bi bi-cash-stack", "Iptal edilmeyen aylik siparis toplami", "Orders", "Index"),
                    CreateCountKpi("active-warehouses", "Aktif Depo", activeWarehouseCount, "bi bi-building", "Aktif depo sayisi", "Warehouses", "Index"),
                    CreateCountKpi("today-shipments", "Bugunku Sevkiyat", todayShipmentCount, "bi bi-truck", "Status=Shipped ve UpdatedDate bugun olan kayitlar", "Orders", "Index"),
                    CreateCountKpi("last30-returns", "Son 30 Gun Iade", last30DayReturnCount, "bi bi-arrow-counterclockwise", "Son 30 gunde acilan iadeler", "Returns", "Index")
                ],
                RoleConstants.Warehouse =>
                [
                    CreateCountKpi("stock-quantity", "Toplam Stok", totalStockQuantity, "bi bi-boxes", "Tum depolardaki toplam stok miktari", "Stocks", "Index"),
                    CreateCountKpi("critical-count", "Kritik Stok", criticalStockCount, "bi bi-exclamation-triangle", "Esik altinda kalan stoklar", "Stocks", "Index"),
                    CreateCountKpi("today-stock-in", "Bugunku Stok Girisi", todayStockInQuantity, "bi bi-box-arrow-in-down", "In ve ReturnIn toplam miktari", "StockMovements", "Index"),
                    CreateCountKpi("today-stock-out", "Bugunku Stok Cikisi", todayStockOutQuantity, "bi bi-box-arrow-up", "Out ve DamageOut toplam miktari", "StockMovements", "Index"),
                    CreateCountKpi("packed-orders", "Paketlenmis Siparis", packedOrderCount, "bi bi-box2-check", "Paketlenmis siparisler", null, null),
                    CreateCountKpi("approved-returns", "Onayli Iade", approvedReturnCount, "bi bi-check2-circle", "Depo islemi bekleyen iadeler", "Returns", "Index"),
                    CreateCountKpi("active-warehouses", "Aktif Depo", activeWarehouseCount, "bi bi-building", "Aktif depo sayisi", "Warehouses", "Index"),
                    CreateCountKpi("recent-movements", "Son 30 Gun Hareket", last30DayMovementCount, "bi bi-arrow-left-right", "Son 30 gundeki hareket kayitlari", "StockMovements", "Index")
                ],
                RoleConstants.Sales =>
                [
                    CreateCountKpi("today-orders", "Bugunku Siparis", todayOrderCount, "bi bi-bag-check", "Bugun acilan siparis sayisi", "Orders", "Index"),
                    CreateCountKpi("open-orders", "Acik Siparis", openOrderCount, "bi bi-receipt", "Acik durumdaki siparisler", "Orders", "Index"),
                    CreateCountKpi("shipped-orders", "Kargoya Verilen Siparis", shippedOrderCount, "bi bi-truck", "Status=Shipped siparisler", "Orders", "Index"),
                    CreateCountKpi("delivered-orders", "Teslim Edilen Siparis", deliveredOrderCount, "bi bi-check2-square", "Status=Delivered siparisler", "Orders", "Index"),
                    CreateCountKpi("pending-returns", "Bekleyen Iade", pendingReturnCount, "bi bi-arrow-counterclockwise", "Beklemede ve onayli iadeler", "Returns", "Index"),
                    CreateMoneyKpi("monthly-revenue", "Bu Ayin Cirosu", monthlyRevenue, "bi bi-cash-stack", "Iptal edilmeyen aylik siparis toplami", "Orders", "Index"),
                    CreateCountKpi("active-products", "Aktif Urun", totalActiveProducts, "bi bi-journal-richtext", "Satisa acik urunler", "Products", "Index"),
                    CreateCountKpi("last30-orders", "Son 30 Gun Siparis", await _context.Orders.AsNoTracking().CountAsync(x => x.OrderDate >= last30Start && x.OrderDate < todayEnd, cancellationToken), "bi bi-graph-up-arrow", "Son 30 gundeki siparis sayisi", "Orders", "Index")
                ],
                RoleConstants.Accounting =>
                [
                    CreateMoneyKpi("monthly-revenue", "Bu Ayin Cirosu", monthlyRevenue, "bi bi-cash-stack", "Iptal edilmeyen aylik siparis toplami", "Reports", "Index"),
                    CreateMoneyKpi("today-revenue", "Bugunku Ciro", todayRevenue, "bi bi-currency-exchange", "Bugun acilan ve iptal edilmeyen siparisler", "Reports", "Index"),
                    CreateMoneyKpi("delivered-revenue", "Teslim Edilmis Siparis Tutari", deliveredRevenue, "bi bi-wallet2", "Teslim edilen siparis toplami", "Orders", "Index"),
                    CreateMoneyKpi("cancelled-revenue", "Iptal Siparis Tutari", cancelledRevenue, "bi bi-x-octagon", "Iptal edilen siparis toplami", "Orders", "Index"),
                    CreateCountKpi("returned-quantity", "Iade Edilen Toplam Miktar", returnedQuantity, "bi bi-arrow-counterclockwise", "Reddedilmeyen iade miktari", "Returns", "Index"),
                    CreateCountKpi("restocked-quantity", "Stoga Alinan Iade Miktari", addedToStockQuantity, "bi bi-box-arrow-in-down", "Stoga geri alinan iade miktari", "Returns", "Index"),
                    CreateCountKpi("order-count", "Siparis Sayisi", orderCount, "bi bi-receipt-cutoff", "Tum siparis kayitlari", "Orders", "Index"),
                    new DashboardKpiDto
                    {
                        Key = "reporting-window",
                        Title = "Raporlanabilir Donem",
                        Value = "Son 30 Gun",
                        Description = "Finans ve siparis trendleri icin aktif bakis penceresi",
                        Icon = "bi bi-calendar-range",
                        ActionController = "Reports",
                        ActionName = "Index"
                    }
                ],
                _ =>
                [
                    CreateCountKpi("active-products", "Aktif Urun", totalActiveProducts, "bi bi-box-seam", "Sistemdeki aktif urunler", "Products", "Index")
                ]
            },
            RecentOrders = recentOrders,
            RecentStockMovements = recentStockMovements,
            CriticalStocks = criticalStocks,
            OrderTrend = orderTrend,
            StockMovementTrend = stockTrend,
            AuditOverview = auditOverview,
            RecentActivities = recentActivities,
            WorkflowOverview = workflowOverview,
            NotificationStats = notificationStats
        };
    }

    private async Task<IReadOnlyList<RecentOrderDto>> BuildRecentOrdersAsync(string roleName, CancellationToken cancellationToken)
    {
        IQueryable<Domain.Entities.Order> query = _context.Orders
            .AsNoTracking();

        if (roleName == RoleConstants.Warehouse)
        {
            query = query.Where(x => x.Status == OrderStatus.Packed || x.Status == OrderStatus.Shipped);
        }

        return await query
            .OrderByDescending(x => x.OrderDate)
            .ThenByDescending(x => x.Id)
            .Take(8)
            .Select(x => new RecentOrderDto
            {
                Id = x.Id,
                OrderNumber = x.OrderNumber,
                CustomerName = x.Customer.FullName,
                Status = OrderStatusWorkflow.GetDisplayName(x.Status),
                TotalAmount = x.TotalAmount,
                OrderDate = x.OrderDate
            })
            .ToListAsync(cancellationToken);
    }

    private async Task<IReadOnlyList<RecentStockMovementDto>> BuildRecentStockMovementsAsync(string roleName, CancellationToken cancellationToken)
    {
        if (roleName is not (RoleConstants.Admin or RoleConstants.Manager or RoleConstants.Warehouse))
        {
            return [];
        }

        var movementRows = await _context.StockMovements
            .AsNoTracking()
            .OrderByDescending(x => x.MovementDate)
            .ThenByDescending(x => x.Id)
            .Take(10)
            .Select(x => new
            {
                x.Id,
                x.Product.SKU,
                ProductName = x.Product.Name,
                WarehouseName = x.Warehouse.Name,
                x.MovementType,
                x.Quantity,
                x.MovementDate,
                x.ReferenceNo
            })
            .ToListAsync(cancellationToken);

        return movementRows.Select(x => new RecentStockMovementDto
        {
            Id = x.Id,
            SKU = x.SKU,
            ProductName = x.ProductName,
            WarehouseName = x.WarehouseName,
            MovementType = GetMovementDisplayName(x.MovementType),
            SignedQuantity = GetSignedQuantity(x.MovementType, x.Quantity),
            MovementDate = x.MovementDate,
            ReferenceNo = x.ReferenceNo
        }).ToList();
    }

    private async Task<IReadOnlyList<CriticalStockDto>> BuildCriticalStocksAsync(string roleName, CancellationToken cancellationToken)
    {
        if (roleName is not (RoleConstants.Admin or RoleConstants.Manager or RoleConstants.Warehouse))
        {
            return [];
        }

        return await _context.Stocks
            .AsNoTracking()
            .Where(x => x.Quantity <= x.Product.CriticalStockLevel)
            .OrderBy(x => x.Quantity - x.Product.CriticalStockLevel)
            .ThenBy(x => x.Product.Name)
            .Take(10)
            .Select(x => new CriticalStockDto
            {
                StockId = x.Id,
                SKU = x.Product.SKU,
                ProductName = x.Product.Name,
                WarehouseName = x.Warehouse.Name,
                Quantity = x.Quantity,
                CriticalStockLevel = x.Product.CriticalStockLevel,
                Difference = x.Quantity - x.Product.CriticalStockLevel
            })
            .ToListAsync(cancellationToken);
    }

    private async Task<IReadOnlyList<OrderTrendPointDto>> BuildOrderTrendAsync(DateTime startDate, DateTime endDate, CancellationToken cancellationToken)
    {
        var grouped = await _context.Orders
            .AsNoTracking()
            .Where(x => x.OrderDate >= startDate && x.OrderDate < endDate)
            .GroupBy(x => x.OrderDate.Date)
            .Select(x => new
            {
                Date = x.Key,
                OrderCount = x.Count(),
                TotalAmount = x.Sum(i => (decimal?)i.TotalAmount) ?? 0m
            })
            .ToListAsync(cancellationToken);

        var dictionary = grouped.ToDictionary(x => x.Date, x => x);
        var result = new List<OrderTrendPointDto>();
        for (var date = startDate.Date; date < endDate.Date; date = date.AddDays(1))
        {
            if (dictionary.TryGetValue(date, out var point))
            {
                result.Add(new OrderTrendPointDto
                {
                    Date = date,
                    OrderCount = point.OrderCount,
                    TotalAmount = point.TotalAmount
                });
            }
            else
            {
                result.Add(new OrderTrendPointDto
                {
                    Date = date,
                    OrderCount = 0,
                    TotalAmount = 0m
                });
            }
        }

        return result;
    }

    private async Task<IReadOnlyList<StockMovementTrendPointDto>> BuildStockMovementTrendAsync(DateTime startDate, DateTime endDate, CancellationToken cancellationToken)
    {
        var grouped = await _context.StockMovements
            .AsNoTracking()
            .Where(x => x.MovementDate >= startDate &&
                        x.MovementDate < endDate &&
                        x.MovementType != StockMovementType.Adjustment)
            .GroupBy(x => x.MovementDate.Date)
            .Select(x => new
            {
                Date = x.Key,
                InQuantity = x.Where(i => i.MovementType == StockMovementType.In || i.MovementType == StockMovementType.ReturnIn)
                    .Sum(i => (int?)i.Quantity) ?? 0,
                OutQuantity = x.Where(i => i.MovementType == StockMovementType.Out || i.MovementType == StockMovementType.DamageOut)
                    .Sum(i => (int?)i.Quantity) ?? 0
            })
            .ToListAsync(cancellationToken);

        var dictionary = grouped.ToDictionary(x => x.Date, x => x);
        var result = new List<StockMovementTrendPointDto>();
        for (var date = startDate.Date; date < endDate.Date; date = date.AddDays(1))
        {
            if (dictionary.TryGetValue(date, out var point))
            {
                result.Add(new StockMovementTrendPointDto
                {
                    Date = date,
                    InQuantity = point.InQuantity,
                    OutQuantity = point.OutQuantity
                });
            }
            else
            {
                result.Add(new StockMovementTrendPointDto
                {
                    Date = date,
                    InQuantity = 0,
                    OutQuantity = 0
                });
            }
        }

        return result;
    }

    private static DashboardKpiDto CreateCountKpi(
        string key,
        string title,
        int value,
        string icon,
        string description,
        string? actionController,
        string? actionName)
    {
        return new DashboardKpiDto
        {
            Key = key,
            Title = title,
            Value = value.ToString("N0", TrCulture),
            Description = description,
            Icon = icon,
            ActionController = actionController,
            ActionName = actionName
        };
    }

    private static DashboardKpiDto CreateMoneyKpi(
        string key,
        string title,
        decimal value,
        string icon,
        string description,
        string? actionController,
        string? actionName)
    {
        return new DashboardKpiDto
        {
            Key = key,
            Title = title,
            Value = string.Format(TrCulture, "{0:N2} TL", value),
            Description = description,
            Icon = icon,
            ActionController = actionController,
            ActionName = actionName
        };
    }

    private static int? GetSignedQuantity(StockMovementType movementType, int quantity)
    {
        return movementType switch
        {
            StockMovementType.In => quantity,
            StockMovementType.ReturnIn => quantity,
            StockMovementType.Out => -quantity,
            StockMovementType.DamageOut => -quantity,
            StockMovementType.Adjustment => null,
            _ => null
        };
    }

    private static string GetMovementDisplayName(StockMovementType movementType)
    {
        return movementType switch
        {
            StockMovementType.In => "Stok Girisi",
            StockMovementType.Out => "Stok Cikisi",
            StockMovementType.Adjustment => "Duzeltme",
            StockMovementType.ReturnIn => "Iade Girisi",
            StockMovementType.DamageOut => "Hasar Cikisi",
            _ => movementType.ToString()
        };
    }

    private static (string Title, string Description) GetRoleConfig(string roleName, string fullName)
    {
        return roleName switch
        {
            RoleConstants.Admin => ($"Hos geldiniz, {fullName}", "Tum modullerden gelen operasyonel ve finansal ozetleri tek ekranda izleyin."),
            RoleConstants.Manager => ($"Hos geldiniz, {fullName}", "Operasyonun urun, siparis, iade ve depo dengesini yonetsel bakisla takip edin."),
            RoleConstants.Warehouse => ($"Hos geldiniz, {fullName}", "Depo operasyonlari, kritik stoklar ve stok hareketleri sizin icin onceliklendirildi."),
            RoleConstants.Sales => ($"Hos geldiniz, {fullName}", "Siparis, iade ve urun akislarinizi satis odakli metriklerle izleyin."),
            RoleConstants.Accounting => ($"Hos geldiniz, {fullName}", "Finansal ozetler ve raporlanabilir siparis verileri muhasebe bakisiyla hazirlandi."),
            _ => ($"Hos geldiniz, {fullName}", "StockPilot ERP ozet ekranindesiniz.")
        };
    }
}
