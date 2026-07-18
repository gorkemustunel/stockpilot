using System.Globalization;
using Microsoft.EntityFrameworkCore;
using StockPilot.Application.Common.Models;
using StockPilot.Application.Common.Services;
using StockPilot.Application.Dashboard;
using StockPilot.Application.Dashboard.Services;
using StockPilot.Domain.Entities;
using StockPilot.Domain.Enums;
using StockPilot.Infrastructure.Persistence;
using StockPilot.Shared.Helpers;

namespace StockPilot.Infrastructure.Services.Dashboard;

public class BusinessInsightService : IBusinessInsightService
{
    private static readonly CultureInfo TrCulture = CultureInfo.GetCultureInfo("tr-TR");
    private readonly AppDbContext _context;
    private readonly ICacheService _cacheService;

    public BusinessInsightService(AppDbContext context, ICacheService cacheService)
    {
        _context = context;
        _cacheService = cacheService;
    }

    public async Task<IReadOnlyList<BusinessInsightDto>> GetInsightsAsync(
        int userId,
        string roleName,
        CancellationToken cancellationToken = default)
    {
        _ = roleName;
        var companyId = await _context.CompanySettings
            .AsNoTracking()
            .Select(x => (int?)x.Id)
            .FirstOrDefaultAsync(cancellationToken) ?? 0;
        var cacheKey = CacheKeyHelper.DashboardInsightsKey(companyId, roleName);

        return await _cacheService.GetOrCreateAsync(
            cacheKey,
            async _ =>
            {
                var now = DateTime.UtcNow;
                var todayStart = now.Date;
                var monthStart = new DateTime(now.Year, now.Month, 1);
                var nextMonthStart = monthStart.AddMonths(1);
                var previousMonthStart = monthStart.AddMonths(-1);
                var last7DaysStart = todayStart.AddDays(-6);
                var last24HoursStart = now.AddHours(-24);
                var last30DaysStart = todayStart.AddDays(-29);

                var candidates = new List<InsightCandidate>();
                var addedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                var stockRows = await _context.Stocks
                    .AsNoTracking()
                    .Select(x => new StockSnapshotRow
                    {
                        ProductId = x.ProductId,
                        WarehouseId = x.WarehouseId,
                        ShelfId = x.ShelfId,
                        Quantity = x.Quantity,
                        CriticalLevel = x.Product.CriticalStockLevel,
                        IsProductActive = x.Product.IsActive,
                        ProductName = x.Product.Name,
                        SKU = x.Product.SKU,
                        WarehouseName = x.Warehouse.Name
                    })
                    .ToListAsync(cancellationToken);

                var recentMovementRows = await _context.StockMovements
                    .AsNoTracking()
                    .Where(x => x.MovementDate >= last7DaysStart && x.MovementDate < now)
                    .Select(x => new StockMovementSnapshotRow
                    {
                        ProductId = x.ProductId,
                        WarehouseId = x.WarehouseId,
                        ShelfId = x.ShelfId,
                        MovementType = x.MovementType,
                        Quantity = x.Quantity,
                        SignedQuantity = x.SignedQuantity,
                        PreviousQuantity = x.PreviousQuantity,
                        NewQuantity = x.NewQuantity,
                        Description = x.Description,
                        MovementDate = x.MovementDate
                    })
                    .ToListAsync(cancellationToken);

                var currentCriticalCount = stockRows.Count(x => x.IsProductActive && x.CriticalLevel > 0 && x.Quantity <= x.CriticalLevel);
                if (currentCriticalCount > 0)
                {
                    AddCandidate(candidates, addedKeys, "stock-critical", new BusinessInsightDto
                    {
                        Title = $"Kritik stokta {currentCriticalCount:N0} urun var.",
                        Description = "Kritik stok listesi acil aksiyon bekliyor.",
                        Severity = "Critical",
                        Icon = "bi bi-exclamation-triangle-fill",
                        Order = 10,
                        CreatedAt = now
                    });
                }

                var safetyStockCount = stockRows.Count(x =>
                    x.IsProductActive &&
                    x.CriticalLevel > 0 &&
                    x.Quantity > x.CriticalLevel &&
                    x.Quantity <= x.CriticalLevel * 2);
                if (safetyStockCount > 0)
                {
                    AddCandidate(candidates, addedKeys, "stock-safety", new BusinessInsightDto
                    {
                        Title = $"Guvenlik stokunun altinda {safetyStockCount:N0} urun bulunuyor.",
                        Description = "Stoklar kritik seviyeye yaklasiyor.",
                        Severity = "Warning",
                        Icon = "bi bi-shield-exclamation",
                        Order = 20,
                        CreatedAt = now
                    });
                }

                var historicalQuantityMap = recentMovementRows
                    .GroupBy(x => (x.ProductId, x.WarehouseId, x.ShelfId))
                    .ToDictionary(
                        x => x.Key,
                        x => x.Sum(GetSignedQuantityFromSnapshot));

                var historicalCriticalCount = stockRows.Count(x =>
                {
                    var recentSignedDelta = historicalQuantityMap.TryGetValue((x.ProductId, x.WarehouseId, x.ShelfId), out var delta)
                        ? delta
                        : 0;

                    var quantitySevenDaysAgo = x.Quantity - recentSignedDelta;
                    return x.IsProductActive && x.CriticalLevel > 0 && quantitySevenDaysAgo <= x.CriticalLevel;
                });

                if (historicalCriticalCount > currentCriticalCount)
                {
                    var decreasedCount = historicalCriticalCount - currentCriticalCount;
                    AddCandidate(candidates, addedKeys, "stock-critical-down", new BusinessInsightDto
                    {
                        Title = $"Son 7 gunde kritik stok sayisi {decreasedCount:N0} azaldi.",
                        Description = "Kritik stok tarafinda olumlu bir iyilesme var.",
                        Severity = "Success",
                        Icon = "bi bi-graph-down-arrow",
                        Order = 30,
                        CreatedAt = now
                    });
                }

                var currentMonthSales = await _context.Orders
                    .AsNoTracking()
                    .Where(x => x.OrderDate >= monthStart && x.OrderDate < nextMonthStart && x.Status != OrderStatus.Cancelled)
                    .SumAsync(x => (decimal?)x.TotalAmount, cancellationToken) ?? 0m;

                var previousMonthSales = await _context.Orders
                    .AsNoTracking()
                    .Where(x => x.OrderDate >= previousMonthStart && x.OrderDate < monthStart && x.Status != OrderStatus.Cancelled)
                    .SumAsync(x => (decimal?)x.TotalAmount, cancellationToken) ?? 0m;

                if (currentMonthSales > 0m || previousMonthSales > 0m)
                {
                    if (previousMonthSales > 0m)
                    {
                        var changeRate = ((currentMonthSales - previousMonthSales) / previousMonthSales) * 100m;
                        var changeText = Math.Abs(changeRate).ToString("N1", TrCulture);

                        AddCandidate(candidates, addedKeys, "sales-month-over-month", new BusinessInsightDto
                        {
                            Title = currentMonthSales >= previousMonthSales
                                ? $"Bu ay satis gecen aya gore %{changeText} artti."
                                : $"Satislar gecen aya gore %{changeText} dustu.",
                            Description = currentMonthSales >= previousMonthSales
                                ? "Aylik satis trendi yukari yonlu."
                                : "Aylik satis trendi asagi yonlu.",
                            Severity = currentMonthSales >= previousMonthSales ? "Success" : "Critical",
                            Icon = currentMonthSales >= previousMonthSales ? "bi bi-graph-up-arrow" : "bi bi-graph-down-arrow",
                            Order = 40,
                            CreatedAt = now
                        });
                    }
                    else
                    {
                        AddCandidate(candidates, addedKeys, "sales-month-over-month", new BusinessInsightDto
                        {
                            Title = "Bu ay satis gecen aya gore yeni bir baslangic gosteriyor.",
                            Description = "Gecen ay veri olmadigi icin karsilastirma sinirli.",
                            Severity = "Info",
                            Icon = "bi bi-graph-up-arrow",
                            Order = 40,
                            CreatedAt = now
                        });
                    }
                }

        var currentCategorySales = await _context.OrderItems
            .AsNoTracking()
            .Where(x => x.Order.OrderDate >= monthStart &&
                        x.Order.OrderDate < nextMonthStart &&
                        x.Order.Status != OrderStatus.Cancelled)
            .GroupBy(x => x.Product.Category.Name)
            .Select(x => new CategorySalesRow
            {
                CategoryName = x.Key ?? "Belirsiz",
                TotalAmount = x.Sum(i => i.LineTotal)
            })
            .ToListAsync(cancellationToken);

        var previousCategorySales = await _context.OrderItems
            .AsNoTracking()
            .Where(x => x.Order.OrderDate >= previousMonthStart &&
                        x.Order.OrderDate < monthStart &&
                        x.Order.Status != OrderStatus.Cancelled)
            .GroupBy(x => x.Product.Category.Name)
            .Select(x => new CategorySalesRow
            {
                CategoryName = x.Key ?? "Belirsiz",
                TotalAmount = x.Sum(i => i.LineTotal)
            })
            .ToListAsync(cancellationToken);

        var categoryGrowth = currentCategorySales
            .Select(x =>
            {
                var previousAmount = previousCategorySales.FirstOrDefault(p => p.CategoryName == x.CategoryName)?.TotalAmount ?? 0m;
                return new
                {
                    x.CategoryName,
                    Delta = x.TotalAmount - previousAmount,
                    CurrentAmount = x.TotalAmount,
                    PreviousAmount = previousAmount
                };
            })
            .OrderByDescending(x => x.Delta)
            .FirstOrDefault(x => x.Delta > 0m);

        if (categoryGrowth is not null)
        {
            AddCandidate(candidates, addedKeys, "sales-category-growth", new BusinessInsightDto
            {
                Title = $"En cok buyuyen kategori {categoryGrowth.CategoryName}.",
                Description = $"Kategori satisi gecen aya gore %{((categoryGrowth.Delta / Math.Max(categoryGrowth.PreviousAmount, 1m)) * 100m).ToString("N1", TrCulture)} arttı.",
                Severity = "Success",
                Icon = "bi bi-diagram-3",
                Order = 50,
                CreatedAt = now
            });
        }

        var topProduct = await _context.OrderItems
            .AsNoTracking()
            .Where(x => x.Order.OrderDate >= monthStart &&
                        x.Order.OrderDate < nextMonthStart &&
                        x.Order.Status != OrderStatus.Cancelled)
            .GroupBy(x => new { x.ProductId, x.Product.SKU, x.Product.Name })
            .Select(x => new
            {
                x.Key.ProductId,
                x.Key.SKU,
                x.Key.Name,
                SoldQuantity = x.Sum(i => i.Quantity),
                Revenue = x.Sum(i => i.LineTotal)
            })
            .OrderByDescending(x => x.SoldQuantity)
            .ThenByDescending(x => x.Revenue)
            .FirstOrDefaultAsync(cancellationToken);

        if (topProduct is not null && topProduct.SoldQuantity > 0)
        {
            AddCandidate(candidates, addedKeys, "sales-top-product", new BusinessInsightDto
            {
                Title = $"En cok satan urun {topProduct.Name}.",
                Description = $"{topProduct.SKU} kodlu urun bu ay {topProduct.SoldQuantity:N0} adet satildi.",
                Severity = "Info",
                Icon = "bi bi-trophy",
                Order = 60,
                CreatedAt = now
            });
        }

        var pendingWorkflowCount = await _context.WorkflowInstances
            .AsNoTracking()
            .CountAsync(x =>
                    x.Status == WorkflowInstanceStatus.Created ||
                    x.Status == WorkflowInstanceStatus.WaitingApproval ||
                    x.Status == WorkflowInstanceStatus.RevisionRequested,
                cancellationToken);

        if (pendingWorkflowCount > 0)
        {
            AddCandidate(candidates, addedKeys, "workflow-pending", new BusinessInsightDto
            {
                Title = $"Bekleyen onay sayisi {pendingWorkflowCount:N0}.",
                Description = "Workflow merkezi onay bekleyen kayitlar iceriyor.",
                Severity = "Warning",
                Icon = "bi bi-hourglass-split",
                Order = 70,
                CreatedAt = now
            });
        }

        var completedWorkflowCount = await _context.WorkflowInstances
            .AsNoTracking()
            .CountAsync(x =>
                (x.Status == WorkflowInstanceStatus.Completed || x.Status == WorkflowInstanceStatus.Applied) &&
                x.CompletedAtUtc.HasValue &&
                x.CompletedAtUtc.Value >= last24HoursStart,
                cancellationToken);

        if (completedWorkflowCount > 0)
        {
            AddCandidate(candidates, addedKeys, "workflow-completed", new BusinessInsightDto
            {
                Title = $"Son 24 saatte {completedWorkflowCount:N0} workflow tamamlandi.",
                Description = "Tamamlanan is akisi sayisi canli olarak izleniyor.",
                Severity = "Success",
                Icon = "bi bi-check2-circle",
                Order = 80,
                CreatedAt = now
            });
        }

        var currentOrderItemQuantity = await _context.OrderItems
            .AsNoTracking()
            .Where(x => x.Order.OrderDate >= monthStart &&
                        x.Order.OrderDate < nextMonthStart &&
                        x.Order.Status != OrderStatus.Cancelled)
            .SumAsync(x => (int?)x.Quantity, cancellationToken) ?? 0;

        var previousOrderItemQuantity = await _context.OrderItems
            .AsNoTracking()
            .Where(x => x.Order.OrderDate >= previousMonthStart &&
                        x.Order.OrderDate < monthStart &&
                        x.Order.Status != OrderStatus.Cancelled)
            .SumAsync(x => (int?)x.Quantity, cancellationToken) ?? 0;

        var currentReturnQuantity = await _context.ReturnItems
            .AsNoTracking()
            .Where(x => x.ReturnHeader.CreatedDate >= monthStart &&
                        x.ReturnHeader.CreatedDate < nextMonthStart &&
                        x.ReturnHeader.Status != ReturnStatus.Rejected)
            .SumAsync(x => (int?)x.Quantity, cancellationToken) ?? 0;

        var previousReturnQuantity = await _context.ReturnItems
            .AsNoTracking()
            .Where(x => x.ReturnHeader.CreatedDate >= previousMonthStart &&
                        x.ReturnHeader.CreatedDate < monthStart &&
                        x.ReturnHeader.Status != ReturnStatus.Rejected)
            .SumAsync(x => (int?)x.Quantity, cancellationToken) ?? 0;

        if (currentOrderItemQuantity > 0 || previousOrderItemQuantity > 0)
        {
            var currentReturnRate = currentOrderItemQuantity == 0
                ? 0m
                : (decimal)currentReturnQuantity / currentOrderItemQuantity * 100m;
            var previousReturnRate = previousOrderItemQuantity == 0
                ? 0m
                : (decimal)previousReturnQuantity / previousOrderItemQuantity * 100m;

            if (currentReturnRate > previousReturnRate)
            {
                AddCandidate(candidates, addedKeys, "return-rate-up", new BusinessInsightDto
                {
                    Title = "Iade orani gecen aya gore artti.",
                    Description = $"Mevcut oran %{currentReturnRate.ToString("N1", TrCulture)} seviyesinde.",
                    Severity = "Warning",
                    Icon = "bi bi-arrow-up-right-circle",
                    Order = 90,
                    CreatedAt = now
                });
            }
            else if (currentReturnRate < previousReturnRate)
            {
                AddCandidate(candidates, addedKeys, "return-rate-down", new BusinessInsightDto
                {
                    Title = "Iade orani gecen aya gore dustu.",
                    Description = $"Mevcut oran %{currentReturnRate.ToString("N1", TrCulture)} seviyesinde.",
                    Severity = "Success",
                    Icon = "bi bi-arrow-down-right-circle",
                    Order = 90,
                    CreatedAt = now
                });
            }
        }

        var busiestWarehouse = await _context.StockMovements
            .AsNoTracking()
            .Where(x => x.MovementDate >= last30DaysStart && x.MovementDate < now)
            .GroupBy(x => x.Warehouse.Name)
            .Select(x => new
            {
                WarehouseName = x.Key ?? "Belirsiz",
                MovementCount = x.Count()
            })
            .OrderByDescending(x => x.MovementCount)
            .ThenBy(x => x.WarehouseName)
            .FirstOrDefaultAsync(cancellationToken);

        if (busiestWarehouse is not null && busiestWarehouse.MovementCount > 0)
        {
            AddCandidate(candidates, addedKeys, "warehouse-busiest", new BusinessInsightDto
            {
                Title = $"En yogun depo {busiestWarehouse.WarehouseName}.",
                Description = $"Son 30 gunde {busiestWarehouse.MovementCount:N0} stok hareketi kaydedildi.",
                Severity = "Info",
                Icon = "bi bi-building",
                Order = 100,
                CreatedAt = now
            });
        }

        var lowestStockWarehouse = await _context.Stocks
            .AsNoTracking()
            .GroupBy(x => x.Warehouse.Name)
            .Select(x => new
            {
                WarehouseName = x.Key ?? "Belirsiz",
                Quantity = x.Sum(i => i.Quantity)
            })
            .OrderBy(x => x.Quantity)
            .ThenBy(x => x.WarehouseName)
            .FirstOrDefaultAsync(cancellationToken);

        if (lowestStockWarehouse is not null)
        {
            AddCandidate(candidates, addedKeys, "warehouse-low-stock", new BusinessInsightDto
            {
                Title = $"En dusuk stoklu depo {lowestStockWarehouse.WarehouseName}.",
                Description = $"Depo toplam stok miktari {lowestStockWarehouse.Quantity:N0} adet.",
                Severity = "Warning",
                Icon = "bi bi-box-seam",
                Order = 110,
                CreatedAt = now
            });
        }

        var unsoldProductCount = await _context.Products
            .AsNoTracking()
            .CountAsync(x =>
                x.IsActive &&
                !x.OrderItems.Any(oi =>
                    oi.Order.OrderDate >= last30DaysStart &&
                    oi.Order.OrderDate < now &&
                    oi.Order.Status != OrderStatus.Cancelled),
                cancellationToken);

        if (unsoldProductCount > 0)
        {
            AddCandidate(candidates, addedKeys, "product-unsold", new BusinessInsightDto
            {
                Title = $"Son 30 gunde hic satilmayan {unsoldProductCount:N0} urun var.",
                Description = "Ticari performans takibi icin dikkat edilmesi gereken urunler.",
                Severity = "Warning",
                Icon = "bi bi-box",
                Order = 120,
                CreatedAt = now
            });
        }

        var firstTimeSoldCount = await _context.OrderItems
            .AsNoTracking()
            .Where(x => x.Order.OrderDate >= last30DaysStart &&
                        x.Order.OrderDate < now &&
                        x.Order.Status != OrderStatus.Cancelled)
            .GroupBy(x => new { x.ProductId })
            .Select(x => new
            {
                x.Key.ProductId,
                FirstSaleDate = x.Min(i => i.Order.OrderDate)
            })
            .CountAsync(x => x.FirstSaleDate >= last30DaysStart && x.FirstSaleDate < now, cancellationToken);

        if (firstTimeSoldCount > 0)
        {
            AddCandidate(candidates, addedKeys, "product-first-sale", new BusinessInsightDto
            {
                Title = $"Son 30 gunde ilk kez satilan {firstTimeSoldCount:N0} yeni urun var.",
                Description = "Yeni urunler pazarda ilk satisini gerceklestirdi.",
                Severity = "Success",
                Icon = "bi bi-stars",
                Order = 130,
                CreatedAt = now
            });
        }

        var pendingPurchaseOrderCount = await _context.PurchaseOrders
            .AsNoTracking()
            .CountAsync(x =>
                    x.Status == PurchaseOrderStatus.Draft ||
                    x.Status == PurchaseOrderStatus.Approved ||
                    x.Status == PurchaseOrderStatus.Ordered,
                cancellationToken);

        if (pendingPurchaseOrderCount > 0)
        {
            AddCandidate(candidates, addedKeys, "purchase-pending", new BusinessInsightDto
            {
                Title = $"Bekleyen satin alma siparisi {pendingPurchaseOrderCount:N0}.",
                Description = "Tedari̇k akisi tamamlanmamis kayitlar incelenmeli.",
                Severity = "Warning",
                Icon = "bi bi-receipt",
                Order = 140,
                CreatedAt = now
            });
        }

        var overduePurchaseOrderCount = await _context.PurchaseOrders
            .AsNoTracking()
            .CountAsync(x =>
                    x.ExpectedDeliveryDate.HasValue &&
                    x.ExpectedDeliveryDate.Value < now &&
                    x.Status != PurchaseOrderStatus.Received &&
                    x.Status != PurchaseOrderStatus.Completed &&
                    x.Status != PurchaseOrderStatus.Cancelled,
                cancellationToken);

        if (overduePurchaseOrderCount > 0)
        {
            AddCandidate(candidates, addedKeys, "purchase-overdue", new BusinessInsightDto
            {
                Title = $"Teslim tarihi gecen {overduePurchaseOrderCount:N0} satin alma siparisi var.",
                Description = "Gecikmis tedarik kayitlari oncelikli takip edilmeli.",
                Severity = "Critical",
                Icon = "bi bi-exclamation-octagon",
                Order = 150,
                CreatedAt = now
            });
        }

        var unreadNotificationCount = await _context.NotificationRecipients
            .AsNoTracking()
            .CountAsync(x =>
                x.ApplicationUserId == userId &&
                !x.IsArchived &&
                !x.IsRead,
                cancellationToken);

        if (unreadNotificationCount > 0)
        {
            AddCandidate(candidates, addedKeys, "notification-unread", new BusinessInsightDto
            {
                Title = $"Okunmamis bildirim sayisi {unreadNotificationCount:N0}.",
                Description = "Kullanici bazli bildirim kutusu takip edilmeli.",
                Severity = "Info",
                Icon = "bi bi-bell",
                Order = 160,
                CreatedAt = now
            });
        }

        var auditCount = await _context.AuditLogs
            .AsNoTracking()
            .CountAsync(x => x.TimestampUtc >= last24HoursStart, cancellationToken);

        if (auditCount > 0)
        {
            AddCandidate(candidates, addedKeys, "audit-last24h", new BusinessInsightDto
            {
                Title = $"Son 24 saatte {auditCount:N0} islem yapildi.",
                Description = "Audit akisi guvenlik ve izlenebilirlik icin takip ediliyor.",
                Severity = "Info",
                Icon = "bi bi-activity",
                Order = 170,
                CreatedAt = now
            });
        }

                return candidates
                    .OrderBy(x => SeverityRank(x.Insight.Severity))
                    .ThenBy(x => x.Insight.Order)
                    .ThenByDescending(x => x.Insight.CreatedAt)
                    .Take(8)
                    .Select(x => x.Insight)
                    .ToList();
            },
            new CacheEntryOptionsDto
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10),
                SlidingExpiration = TimeSpan.FromMinutes(3)
            },
            cancellationToken);
    }

    private static void AddCandidate(
        ICollection<InsightCandidate> candidates,
        ISet<string> keys,
        string key,
        BusinessInsightDto insight)
    {
        if (keys.Add(key))
        {
            candidates.Add(new InsightCandidate(key, insight));
        }
    }

    private static int GetSignedQuantityFromSnapshot(StockMovementSnapshotRow row)
    {
        if (row.SignedQuantity.HasValue)
        {
            return row.SignedQuantity.Value;
        }

        return row.MovementType switch
        {
            StockMovementType.In or StockMovementType.ReturnIn => row.Quantity,
            StockMovementType.Out or StockMovementType.DamageOut => -row.Quantity,
            StockMovementType.Adjustment when row.PreviousQuantity.HasValue && row.NewQuantity.HasValue => row.NewQuantity.Value - row.PreviousQuantity.Value,
            _ => 0
        };
    }

    private static int SeverityRank(string severity)
    {
        return severity switch
        {
            "Critical" => 0,
            "Warning" => 1,
            "Success" => 2,
            _ => 3
        };
    }

    private sealed record InsightCandidate(string Key, BusinessInsightDto Insight);

    private sealed class StockSnapshotRow
    {
        public int ProductId { get; set; }
        public int WarehouseId { get; set; }
        public int ShelfId { get; set; }
        public int Quantity { get; set; }
        public int CriticalLevel { get; set; }
        public bool IsProductActive { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string SKU { get; set; } = string.Empty;
        public string WarehouseName { get; set; } = string.Empty;
    }

    private sealed class StockMovementSnapshotRow
    {
        public int ProductId { get; set; }
        public int WarehouseId { get; set; }
        public int ShelfId { get; set; }
        public StockMovementType MovementType { get; set; }
        public int Quantity { get; set; }
        public int? SignedQuantity { get; set; }
        public int? PreviousQuantity { get; set; }
        public int? NewQuantity { get; set; }
        public string? Description { get; set; }
        public DateTime MovementDate { get; set; }
    }

    private sealed class CategorySalesRow
    {
        public string CategoryName { get; set; } = string.Empty;
        public decimal TotalAmount { get; set; }
    }
}
