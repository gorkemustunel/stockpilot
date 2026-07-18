using System.Globalization;
using Microsoft.EntityFrameworkCore;
using StockPilot.Application.Audits.Services;
using StockPilot.Application.BackgroundJobs.Services;
using StockPilot.Application.Dashboard;
using StockPilot.Application.Dashboard.Services;
using StockPilot.Application.Notifications.Services;
using StockPilot.Application.Notifications.Dtos;
using StockPilot.Application.Settings.Services;
using StockPilot.Application.Workflows.Services;
using StockPilot.Application.Orders;
using StockPilot.Application.Returns;
using StockPilot.Application.Common.Models;
using StockPilot.Application.Common.Services;
using StockPilot.Domain.Enums;
using StockPilot.Infrastructure.Persistence;
using StockPilot.Shared.Constants;
using StockPilot.Shared.Helpers;

namespace StockPilot.Infrastructure.Services.Dashboard;

public class DashboardService : IDashboardService
{
    private static readonly CultureInfo TrCulture = CultureInfo.GetCultureInfo("tr-TR");
    private readonly IAuditService _auditService;
    private readonly AppDbContext _context;
    private readonly IBusinessInsightService _businessInsightService;
    private readonly IBackgroundJobMonitoringService _backgroundJobMonitoringService;
    private readonly INotificationService _notificationService;
    private readonly IDashboardPresenceTracker _presenceTracker;
    private readonly ICompanySettingService _companySettingService;
    private readonly ICacheService _cacheService;
    private readonly IWorkflowService _workflowService;

    public DashboardService(
        AppDbContext context,
        IAuditService auditService,
        IWorkflowService workflowService,
        IBusinessInsightService businessInsightService,
        IBackgroundJobMonitoringService backgroundJobMonitoringService,
        INotificationService notificationService,
        IDashboardPresenceTracker presenceTracker,
        ICompanySettingService companySettingService,
        ICacheService cacheService)
    {
        _context = context;
        _auditService = auditService;
        _workflowService = workflowService;
        _businessInsightService = businessInsightService;
        _backgroundJobMonitoringService = backgroundJobMonitoringService;
        _notificationService = notificationService;
        _presenceTracker = presenceTracker;
        _companySettingService = companySettingService;
        _cacheService = cacheService;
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
        var companySettings = await _companySettingService.GetAsync(cancellationToken);
        var currencyCode = companySettings.CurrencyCode;
        var cacheKey = CacheKeyHelper.DashboardSummaryKey(companySettings.Id, userId, roleName);

        return await _cacheService.GetOrCreateAsync(
            cacheKey,
            async _ =>
            {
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
        var analyticsCharts = await BuildAnalyticsChartsAsync(last30Start, todayEnd, monthStart.AddMonths(-11), monthEnd, currencyCode, cancellationToken);
        var auditOverview = roleName == RoleConstants.Admin
            ? await _auditService.GetOverviewAsync(cancellationToken)
            : null;
        var recentActivities = await _auditService.GetRecentActivitiesAsync(20, cancellationToken);
        var workflowOverview = await _workflowService.GetOverviewAsync(cancellationToken);
        var notificationStats = await _notificationService.GetStatsAsync(userId, roleName, cancellationToken);
        var businessInsights = await _businessInsightService.GetInsightsAsync(userId, roleName, cancellationToken);
        var backgroundJobs = await _backgroundJobMonitoringService.GetOverviewAsync(cancellationToken);

        return new DashboardSummaryDto
        {
            FullName = fullName,
            RoleName = roleName,
            CurrencyCode = currencyCode,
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
                    CreateMoneyKpi("monthly-revenue", "Bu Ayin Cirosu", monthlyRevenue, "bi bi-cash-stack", "Iptal edilmeyen aylik siparis toplami", "Orders", "Index", currencyCode),
                    CreateCountKpi("active-warehouses", "Aktif Depo Sayisi", activeWarehouseCount, "bi bi-building", "Operasyonda kullanilan depolar", "Warehouses", "Index"),
                    CreateCountKpi("recent-movements", "Son 30 Gun Stok Hareketi", last30DayMovementCount, "bi bi-arrow-left-right", "Son 30 gundeki stok hareket kayitlari", "StockMovements", "Index")
                ],
                RoleConstants.Manager =>
                [
                    CreateCountKpi("active-products", "Aktif Urun", totalActiveProducts, "bi bi-box-seam", "Operasyonda kullanilan urunler", "Products", "Index"),
                    CreateCountKpi("critical-count", "Kritik Stok", criticalStockCount, "bi bi-exclamation-triangle", "Mudahale bekleyen kritik stoklar", "Stocks", "Index"),
                    CreateCountKpi("open-orders", "Acik Siparis", openOrderCount, "bi bi-hourglass-split", "Hazirlama ve sevkiyat surecindeki siparisler", "Orders", "Index"),
                    CreateCountKpi("pending-returns", "Bekleyen Iade", pendingReturnCount, "bi bi-arrow-repeat", "Beklemede ve onayli iadeler", "Returns", "Index"),
                    CreateMoneyKpi("monthly-revenue", "Bu Ayin Cirosu", monthlyRevenue, "bi bi-cash-stack", "Iptal edilmeyen aylik siparis toplami", "Orders", "Index", currencyCode),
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
                    CreateMoneyKpi("monthly-revenue", "Bu Ayin Cirosu", monthlyRevenue, "bi bi-cash-stack", "Iptal edilmeyen aylik siparis toplami", "Orders", "Index", currencyCode),
                    CreateCountKpi("active-products", "Aktif Urun", totalActiveProducts, "bi bi-journal-richtext", "Satisa acik urunler", "Products", "Index"),
                    CreateCountKpi("last30-orders", "Son 30 Gun Siparis", await _context.Orders.AsNoTracking().CountAsync(x => x.OrderDate >= last30Start && x.OrderDate < todayEnd, cancellationToken), "bi bi-graph-up-arrow", "Son 30 gundeki siparis sayisi", "Orders", "Index")
                ],
                RoleConstants.Accounting =>
                [
                    CreateMoneyKpi("monthly-revenue", "Bu Ayin Cirosu", monthlyRevenue, "bi bi-cash-stack", "Iptal edilmeyen aylik siparis toplami", "Reports", "Index", currencyCode),
                    CreateMoneyKpi("today-revenue", "Bugunku Ciro", todayRevenue, "bi bi-currency-exchange", "Bugun acilan ve iptal edilmeyen siparisler", "Reports", "Index", currencyCode),
                    CreateMoneyKpi("delivered-revenue", "Teslim Edilmis Siparis Tutari", deliveredRevenue, "bi bi-wallet2", "Teslim edilen siparis toplami", "Orders", "Index", currencyCode),
                    CreateMoneyKpi("cancelled-revenue", "Iptal Siparis Tutari", cancelledRevenue, "bi bi-x-octagon", "Iptal edilen siparis toplami", "Orders", "Index", currencyCode),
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
            AnalyticsCharts = analyticsCharts,
            BusinessInsights = businessInsights,
            BackgroundJobs = backgroundJobs,
            AuditOverview = auditOverview,
            RecentActivities = recentActivities,
            WorkflowOverview = workflowOverview,
            NotificationStats = notificationStats,
            OnlineUsersCount = _presenceTracker.GetOnlineUserCount()
        };
            },
            new CacheEntryOptionsDto
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5),
                SlidingExpiration = TimeSpan.FromMinutes(2)
            },
            cancellationToken);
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

    private async Task<IReadOnlyList<DashboardChartDto>> BuildAnalyticsChartsAsync(
        DateTime last30Start,
        DateTime last30End,
        DateTime last12MonthsStart,
        DateTime last12MonthsEnd,
        string currencyCode,
        CancellationToken cancellationToken)
    {
        var salesTrendRows = await _context.Orders
            .AsNoTracking()
            .Where(x => x.OrderDate >= last30Start &&
                        x.OrderDate < last30End &&
                        x.Status != OrderStatus.Cancelled)
            .GroupBy(x => x.OrderDate.Date)
            .Select(x => new
            {
                Date = x.Key,
                OrderCount = x.Count(),
                TotalAmount = x.Sum(i => (decimal?)i.TotalAmount) ?? 0m
            })
            .ToListAsync(cancellationToken);

        var movementTrendRows = await _context.StockMovements
            .AsNoTracking()
            .Where(x => x.MovementDate >= last30Start &&
                        x.MovementDate < last30End &&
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

        var topProductRows = await _context.OrderItems
            .AsNoTracking()
            .Where(x => x.Order.Status != OrderStatus.Cancelled)
            .GroupBy(x => new
            {
                x.ProductId,
                x.Product.SKU,
                x.Product.Name
            })
            .Select(x => new
            {
                x.Key.SKU,
                x.Key.Name,
                SoldQuantity = x.Sum(i => i.Quantity),
                SoldAmount = x.Sum(i => i.LineTotal)
            })
            .OrderByDescending(x => x.SoldQuantity)
            .ThenByDescending(x => x.SoldAmount)
            .Take(10)
            .ToListAsync(cancellationToken);

        var categoryRows = await _context.Products
            .AsNoTracking()
            .Where(x => !x.IsDeleted && x.CategoryId != 0)
            .GroupBy(x => x.Category.Name)
            .Select(x => new
            {
                CategoryName = x.Key,
                ProductCount = x.Count()
            })
            .OrderByDescending(x => x.ProductCount)
            .ThenBy(x => x.CategoryName)
            .ToListAsync(cancellationToken);

        var orderStatusRows = await _context.Orders
            .AsNoTracking()
            .GroupBy(x => x.Status)
            .Select(x => new
            {
                Status = x.Key,
                Count = x.Count()
            })
            .ToListAsync(cancellationToken);

        var workflowStatusRows = await _context.WorkflowInstances
            .AsNoTracking()
            .GroupBy(x => x.Status)
            .Select(x => new
            {
                Status = x.Key,
                Count = x.Count()
            })
            .ToListAsync(cancellationToken);

        var warehouseStockRows = await _context.Stocks
            .AsNoTracking()
            .GroupBy(x => x.Warehouse.Name)
            .Select(x => new
            {
                WarehouseName = x.Key,
                Quantity = x.Sum(i => i.Quantity)
            })
            .OrderByDescending(x => x.Quantity)
            .ThenBy(x => x.WarehouseName)
            .Take(10)
            .ToListAsync(cancellationToken);

        var monthlySalesRows = await _context.Orders
            .AsNoTracking()
            .Where(x => x.OrderDate >= last12MonthsStart &&
                        x.OrderDate < last12MonthsEnd &&
                        x.Status != OrderStatus.Cancelled)
            .GroupBy(x => new { x.OrderDate.Year, x.OrderDate.Month })
            .Select(x => new
            {
                x.Key.Year,
                x.Key.Month,
                TotalAmount = x.Sum(i => (decimal?)i.TotalAmount) ?? 0m
            })
            .ToListAsync(cancellationToken);

        var dailySalesMap = salesTrendRows.ToDictionary(x => x.Date, x => x);
        var dailyMovementMap = movementTrendRows.ToDictionary(x => x.Date, x => x);
        var monthlySalesMap = monthlySalesRows.ToDictionary(x => (x.Year, x.Month), x => x.TotalAmount);

        var salesTrendLabels = new List<string>();
        var salesTrendCounts = new List<decimal>();
        var salesTrendAmounts = new List<decimal>();
        var movementTrendInValues = new List<decimal>();
        var movementTrendOutValues = new List<decimal>();

        for (var date = last30Start.Date; date < last30End.Date; date = date.AddDays(1))
        {
            salesTrendLabels.Add(date.ToString("dd MMM", TrCulture));
            if (dailySalesMap.TryGetValue(date, out var row))
            {
                salesTrendCounts.Add(row.OrderCount);
                salesTrendAmounts.Add(row.TotalAmount);
            }
            else
            {
                salesTrendCounts.Add(0);
                salesTrendAmounts.Add(0);
            }

            if (dailyMovementMap.TryGetValue(date, out var movementRow))
            {
                movementTrendInValues.Add(movementRow.InQuantity);
                movementTrendOutValues.Add(movementRow.OutQuantity);
            }
            else
            {
                movementTrendInValues.Add(0);
                movementTrendOutValues.Add(0);
            }
        }

        var monthlyLabels = new List<string>();
        var monthlyValues = new List<decimal>();
        for (var monthCursor = last12MonthsStart.Date; monthCursor < last12MonthsEnd.Date; monthCursor = monthCursor.AddMonths(1))
        {
            monthlyLabels.Add(monthCursor.ToString("MMM yyyy", TrCulture));
            monthlyValues.Add(monthlySalesMap.TryGetValue((monthCursor.Year, monthCursor.Month), out var total) ? total : 0m);
        }

        var orderStatusLabels = new List<string>();
        var orderStatusValues = new List<decimal>();
        foreach (var status in new[]
        {
                     OrderStatus.New,
                     OrderStatus.Preparing,
                     OrderStatus.Packed,
                     OrderStatus.Shipped,
                     OrderStatus.Delivered,
                     OrderStatus.Cancelled,
                     OrderStatus.Returned
                 })
        {
            orderStatusLabels.Add(OrderStatusWorkflow.GetDisplayName(status));
            orderStatusValues.Add(orderStatusRows.FirstOrDefault(x => x.Status == status)?.Count ?? 0);
        }

        var workflowLabels = new List<string> { "Bekleyen", "Onaylanan", "Reddedilen" };
        var workflowValues = new List<decimal>
        {
            workflowStatusRows.Where(x => x.Status is WorkflowInstanceStatus.Created or WorkflowInstanceStatus.WaitingApproval or WorkflowInstanceStatus.RevisionRequested)
                .Sum(x => x.Count),
            workflowStatusRows.Where(x => x.Status is WorkflowInstanceStatus.Approved or WorkflowInstanceStatus.Applied or WorkflowInstanceStatus.Completed)
                .Sum(x => x.Count),
            workflowStatusRows.Where(x => x.Status is WorkflowInstanceStatus.Rejected or WorkflowInstanceStatus.Cancelled)
                .Sum(x => x.Count)
        };

        return
        [
            new DashboardChartDto
            {
                Key = "salesTrend30Days",
                Title = "Son 30 Gun Satis Trendi",
                Description = "Gunluk siparis sayisi ve tutar degisimini takip edin.",
                Type = "line",
                CurrencyCode = currencyCode,
                HasData = salesTrendRows.Any(x => x.OrderCount > 0 || x.TotalAmount > 0m),
                Labels = salesTrendLabels,
                Datasets =
                [
                    new DashboardChartDatasetDto
                    {
                        Label = "Siparis Sayisi",
                        Data = salesTrendCounts,
                        BorderColor = "#1d4ed8",
                        BackgroundColor = "rgba(29, 78, 216, 0.12)",
                        Fill = false,
                        Tension = 0.35,
                        ValueFormat = "number"
                    },
                    new DashboardChartDatasetDto
                    {
                        Label = "Toplam Tutar",
                        Data = salesTrendAmounts,
                        BorderColor = "#0f766e",
                        BackgroundColor = "rgba(15, 118, 110, 0.14)",
                        Fill = true,
                        Tension = 0.35,
                        YAxisId = "y1",
                        ValueFormat = "currency"
                    }
                ]
            },
            new DashboardChartDto
            {
                Key = "stockMovementInOut",
                Title = "Stok Hareketleri (In / Out)",
                Description = "Son 30 gunde giris ve cikis miktarlari.",
                Type = "bar",
                HasData = movementTrendRows.Any(x => x.InQuantity > 0 || x.OutQuantity > 0),
                Labels = salesTrendLabels,
                Datasets =
                [
                    new DashboardChartDatasetDto
                    {
                        Label = "Giris",
                        Data = movementTrendInValues,
                        BackgroundColor = "rgba(15, 118, 110, 0.75)",
                        BorderColor = "#0f766e",
                        BorderRadius = 12,
                        ValueFormat = "number"
                    },
                    new DashboardChartDatasetDto
                    {
                        Label = "Cikis",
                        Data = movementTrendOutValues,
                        BackgroundColor = "rgba(194, 65, 12, 0.75)",
                        BorderColor = "#c2410c",
                        BorderRadius = 12,
                        ValueFormat = "number"
                    }
                ]
            },
            new DashboardChartDto
            {
                Key = "topProducts",
                Title = "En Cok Satilan 10 Urun",
                Description = "Satis miktarina gore en cok tercih edilen urunler.",
                Type = "bar",
                Horizontal = true,
                HasData = topProductRows.Any(),
                Labels = topProductRows.Select(x => $"{x.SKU} - {x.Name}").ToList(),
                Datasets =
                [
                    new DashboardChartDatasetDto
                    {
                        Label = "Satilan Miktar",
                        Data = topProductRows.Select(x => (decimal)x.SoldQuantity).ToList(),
                        BackgroundColor = "rgba(30, 64, 175, 0.78)",
                        BorderColor = "#1e40af",
                        BorderRadius = 12,
                        ValueFormat = "number"
                    }
                ]
            },
            new DashboardChartDto
            {
                Key = "categoryDistribution",
                Title = "Kategori Bazli Urun Dagilimi",
                Description = "Aktif urunlerin kategori dagilimini gorun.",
                Type = "doughnut",
                HasData = categoryRows.Any(),
                Labels = categoryRows.Select(x => x.CategoryName ?? "Belirsiz").ToList(),
                Datasets =
                [
                    new DashboardChartDatasetDto
                    {
                        Label = "Urun Sayisi",
                        Data = categoryRows.Select(x => (decimal)x.ProductCount).ToList(),
                        BackgroundColors = BuildPalette(categoryRows.Count, 0.82),
                        BorderColors = BuildPalette(categoryRows.Count, 1.0),
                        BorderWidth = 1,
                        ValueFormat = "number"
                    }
                ]
            },
            new DashboardChartDto
            {
                Key = "orderStatusDistribution",
                Title = "Siparis Durum Dagilimi",
                Description = "Siparislerin mevcut durumlarini tek bakista inceleyin.",
                Type = "pie",
                HasData = orderStatusRows.Any(x => x.Count > 0),
                Labels = orderStatusLabels,
                Datasets =
                [
                    new DashboardChartDatasetDto
                    {
                        Label = "Siparis Sayisi",
                        Data = orderStatusValues,
                        BackgroundColors = new[]
                        {
                            "rgba(29, 78, 216, 0.82)",
                            "rgba(15, 118, 110, 0.82)",
                            "rgba(245, 158, 11, 0.82)",
                            "rgba(14, 165, 233, 0.82)",
                            "rgba(16, 185, 129, 0.82)",
                            "rgba(249, 115, 22, 0.82)",
                            "rgba(239, 68, 68, 0.82)"
                        },
                        BorderColors = new[]
                        {
                            "#1d4ed8",
                            "#0f766e",
                            "#f59e0b",
                            "#0ea5e9",
                            "#10b981",
                            "#f97316",
                            "#ef4444"
                        },
                        BorderWidth = 1,
                        ValueFormat = "number"
                    }
                ]
            },
            new DashboardChartDto
            {
                Key = "workflowStatusDistribution",
                Title = "Workflow Durumu",
                Description = "Bekleyen, onaylanan ve reddedilen workflow kayitlari.",
                Type = "doughnut",
                HasData = workflowValues.Any(x => x > 0),
                Labels = workflowLabels,
                Datasets =
                [
                    new DashboardChartDatasetDto
                    {
                        Label = "Workflow",
                        Data = workflowValues,
                        BackgroundColors = new[]
                        {
                            "rgba(245, 158, 11, 0.82)",
                            "rgba(15, 118, 110, 0.82)",
                            "rgba(220, 38, 38, 0.82)"
                        },
                        BorderColors = new[]
                        {
                            "#f59e0b",
                            "#0f766e",
                            "#dc2626"
                        },
                        BorderWidth = 1,
                        ValueFormat = "number"
                    }
                ]
            },
            new DashboardChartDto
            {
                Key = "warehouseStock",
                Title = "Depo Bazli Stok",
                Description = "Depolarin toplam stok miktarini karsilastirin.",
                Type = "bar",
                Horizontal = true,
                HasData = warehouseStockRows.Any(),
                Labels = warehouseStockRows.Select(x => x.WarehouseName ?? "Belirsiz").ToList(),
                Datasets =
                [
                    new DashboardChartDatasetDto
                    {
                        Label = "Stok Miktari",
                        Data = warehouseStockRows.Select(x => (decimal)x.Quantity).ToList(),
                        BackgroundColor = "rgba(30, 64, 175, 0.78)",
                        BorderColor = "#1e40af",
                        BorderRadius = 12,
                        ValueFormat = "number"
                    }
                ]
            },
            new DashboardChartDto
            {
                Key = "salesTrend12Months",
                Title = "Son 12 Ay Satis",
                Description = "Aylik ciro trendini izleyin.",
                Type = "line",
                CurrencyCode = currencyCode,
                HasData = monthlySalesRows.Any(x => x.TotalAmount > 0m),
                Labels = monthlyLabels,
                Datasets =
                [
                    new DashboardChartDatasetDto
                    {
                        Label = "Aylik Ciro",
                        Data = monthlyValues,
                        BorderColor = "#7c3aed",
                        BackgroundColor = "rgba(124, 58, 237, 0.12)",
                        Fill = true,
                        Tension = 0.35,
                        ValueFormat = "currency"
                    }
                ]
            }
        ];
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
            NumericValue = value,
            ValueKind = "number",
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
        string? actionName,
        string currencyCode)
    {
        return new DashboardKpiDto
        {
            Key = key,
            Title = title,
            Value = $"{value:N2} {CurrencyDisplayHelper.GetDisplayLabel(currencyCode)}",
            Description = description,
            Icon = icon,
            NumericValue = value,
            ValueKind = "currency",
            CurrencyCode = currencyCode,
            ActionController = actionController,
            ActionName = actionName
        };
    }

    private static IReadOnlyList<string> BuildPalette(int count, double alpha)
    {
        var colors = new[]
        {
            "#1d4ed8",
            "#0f766e",
            "#f59e0b",
            "#7c3aed",
            "#14b8a6",
            "#db2777",
            "#2563eb",
            "#d97706",
            "#16a34a",
            "#475569"
        };

        var result = new List<string>(count);
        for (var i = 0; i < count; i++)
        {
            var color = colors[i % colors.Length];
            result.Add(alpha >= 1.0 ? color : ToRgba(color, alpha));
        }

        return result;
    }

    private static string ToRgba(string hexColor, double alpha)
    {
        var hex = hexColor.TrimStart('#');
        if (hex.Length != 6)
        {
            return hexColor;
        }

        var r = Convert.ToInt32(hex[..2], 16);
        var g = Convert.ToInt32(hex.Substring(2, 2), 16);
        var b = Convert.ToInt32(hex.Substring(4, 2), 16);
        return $"rgba({r}, {g}, {b}, {alpha.ToString(CultureInfo.InvariantCulture)})";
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
