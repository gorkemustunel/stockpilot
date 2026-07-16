using Microsoft.EntityFrameworkCore;
using StockPilot.Application.GlobalSearch.Dtos;
using StockPilot.Application.GlobalSearch.Services;
using StockPilot.Application.Notifications.Dtos;
using StockPilot.Application.Orders;
using StockPilot.Application.Returns;
using StockPilot.Application.StockMovements;
using StockPilot.Domain.Enums;
using StockPilot.Infrastructure.Persistence;
using StockPilot.Shared.Constants;
using StockPilot.Infrastructure.Helpers;

namespace StockPilot.Infrastructure.Services.GlobalSearch;

public class GlobalSearchService : IGlobalSearchService
{
    private const int ExactScore = 100;
    private const int StartsWithScore = 75;
    private const int ContainsScore = 50;
    private const int SecondaryFieldScore = 40;
    private readonly AppDbContext _context;

    public GlobalSearchService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<GlobalSearchResponseDto> SearchAsync(
        string query,
        int userId,
        string roleName,
        int maxResultsPerGroup = 5,
        CancellationToken cancellationToken = default)
    {
        var normalizedRole = NormalizeRole(roleName);
        var normalizedQuery = (query ?? string.Empty).Trim();
        var safeLimit = Math.Clamp(maxResultsPerGroup, 1, 10);
        var quickActions = BuildQuickActions(normalizedRole).ToList();
        if (userId > 0)
        {
            quickActions.Add(CreateQuickAction("notifications", "Bildirimler", "Tum bildirim merkezinizi acin.", "bi bi-bell", "/Notifications"));
        }

        var response = new GlobalSearchResponseDto
        {
            Query = normalizedQuery,
            QuickActions = quickActions
        };

        if (string.IsNullOrWhiteSpace(normalizedQuery))
        {
            return response;
        }

        if (normalizedQuery.Length is < 2 or > 100)
        {
            return response;
        }

        var groups = new List<GlobalSearchGroupDto>();
        if (CanSearchProducts(normalizedRole))
        {
            AddGroup(groups, "products", "Urunler", "bi bi-box-seam",
                await SearchProductsAsync(normalizedQuery, safeLimit, CanOpenProducts(normalizedRole), cancellationToken));
        }

        if (CanSearchCategories(normalizedRole))
        {
            AddGroup(groups, "categories", "Kategoriler", "bi bi-tags",
                await SearchCategoriesAsync(normalizedQuery, safeLimit, CanOpenCategories(normalizedRole), cancellationToken));
        }

        if (CanSearchBrands(normalizedRole))
        {
            AddGroup(groups, "brands", "Markalar", "bi bi-bookmark-star",
                await SearchBrandsAsync(normalizedQuery, safeLimit, CanOpenBrands(normalizedRole), cancellationToken));
        }

        if (CanSearchSuppliers(normalizedRole))
        {
            AddGroup(groups, "suppliers", "Tedarikciler", "bi bi-truck",
                await SearchSuppliersAsync(normalizedQuery, safeLimit, CanOpenSuppliers(normalizedRole), cancellationToken));
        }

        if (CanSearchWarehouses(normalizedRole))
        {
            AddGroup(groups, "warehouses", "Depolar", "bi bi-building",
                await SearchWarehousesAsync(normalizedQuery, safeLimit, CanOpenWarehouses(normalizedRole), cancellationToken));
        }

        if (CanSearchStocks(normalizedRole))
        {
            AddGroup(groups, "stocks", "Stoklar", "bi bi-boxes",
                await SearchStocksAsync(normalizedQuery, safeLimit, CanOpenStocks(normalizedRole), cancellationToken));
        }

        if (CanSearchOrders(normalizedRole))
        {
            AddGroup(groups, "orders", "Siparisler", "bi bi-bag-check",
                await SearchOrdersAsync(normalizedQuery, safeLimit, CanOpenOrders(normalizedRole), cancellationToken));
        }

        if (CanSearchReturns(normalizedRole))
        {
            AddGroup(groups, "returns", "Iadeler", "bi bi-arrow-counterclockwise",
                await SearchReturnsAsync(normalizedQuery, safeLimit, CanOpenReturns(normalizedRole), cancellationToken));
        }

        if (CanSearchStockMovements(normalizedRole))
        {
            AddGroup(groups, "stock-movements", "Stok Hareketleri", "bi bi-arrow-left-right",
                await SearchStockMovementsAsync(normalizedQuery, safeLimit, CanOpenStockMovements(normalizedRole), cancellationToken));
        }

        if (CanSearchAuditLogs(normalizedRole))
        {
            AddGroup(groups, "audit", "Audit Kayitlari", "bi bi-shield-check",
                await SearchAuditLogsAsync(normalizedQuery, safeLimit, cancellationToken));
        }

        if (CanSearchNotifications(normalizedRole))
        {
            AddGroup(groups, "notifications", "Bildirimler", "bi bi-bell",
                await SearchNotificationsAsync(normalizedQuery, safeLimit, userId, cancellationToken));
        }

        AddGroup(groups, "workflow", "Workflow", "bi bi-ui-checks-grid",
            await SearchWorkflowsAsync(normalizedQuery, safeLimit, normalizedRole, cancellationToken));

        response.Groups = groups;
        response.TotalCount = groups.Sum(x => x.Results.Count);
        return response;
    }

    private async Task<IReadOnlyList<GlobalSearchResultDto>> SearchProductsAsync(
        string query,
        int limit,
        bool canNavigate,
        CancellationToken cancellationToken)
    {
        var startsWithPattern = $"{query}%";
        var containsPattern = $"%{query}%";

        var rows = await _context.Products
            .AsNoTracking()
            .Where(x =>
                x.SKU == query ||
                (x.Barcode != null && x.Barcode == query) ||
                x.Name == query ||
                EF.Functions.Like(x.SKU, startsWithPattern) ||
                (x.Barcode != null && EF.Functions.Like(x.Barcode, startsWithPattern)) ||
                EF.Functions.Like(x.Name, startsWithPattern) ||
                EF.Functions.Like(x.SKU, containsPattern) ||
                (x.Barcode != null && EF.Functions.Like(x.Barcode, containsPattern)) ||
                EF.Functions.Like(x.Name, containsPattern) ||
                EF.Functions.Like(x.Category.Name, containsPattern) ||
                EF.Functions.Like(x.Brand.Name, containsPattern))
            .Select(x => new
            {
                x.Id,
                x.Name,
                x.SKU,
                x.Barcode,
                CategoryName = x.Category.Name,
                BrandName = x.Brand.Name,
                x.IsActive,
                Score =
                    x.SKU == query || (x.Barcode != null && x.Barcode == query) || x.Name == query ? ExactScore :
                    EF.Functions.Like(x.SKU, startsWithPattern) || (x.Barcode != null && EF.Functions.Like(x.Barcode, startsWithPattern)) || EF.Functions.Like(x.Name, startsWithPattern) ? StartsWithScore :
                    EF.Functions.Like(x.SKU, containsPattern) || (x.Barcode != null && EF.Functions.Like(x.Barcode, containsPattern)) || EF.Functions.Like(x.Name, containsPattern) ? ContainsScore :
                    SecondaryFieldScore
            })
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Name)
            .Take(limit)
            .ToListAsync(cancellationToken);

        return rows.Select(x => new GlobalSearchResultDto
        {
            Type = "Product",
            Id = x.Id,
            Title = x.Name,
            Subtitle = string.IsNullOrWhiteSpace(x.Barcode) ? x.SKU : $"{x.SKU} • {x.Barcode}",
            Description = $"{x.CategoryName} • {x.BrandName}",
            Icon = "bi bi-box-seam",
            Url = canNavigate ? $"/Products/Detail/{x.Id}" : null,
            BadgeText = x.IsActive ? "Aktif" : "Pasif",
            BadgeVariant = x.IsActive ? "success" : "neutral",
            SearchScore = x.Score
        }).ToList();
    }

    private async Task<IReadOnlyList<GlobalSearchResultDto>> SearchCategoriesAsync(
        string query,
        int limit,
        bool canNavigate,
        CancellationToken cancellationToken)
    {
        var startsWithPattern = $"{query}%";
        var containsPattern = $"%{query}%";

        var rows = await _context.Categories
            .AsNoTracking()
            .Where(x =>
                x.Name == query ||
                EF.Functions.Like(x.Name, startsWithPattern) ||
                EF.Functions.Like(x.Name, containsPattern) ||
                (x.Description != null && EF.Functions.Like(x.Description, containsPattern)))
            .Select(x => new
            {
                x.Id,
                x.Name,
                x.Description,
                x.IsActive,
                Score =
                    x.Name == query ? ExactScore :
                    EF.Functions.Like(x.Name, startsWithPattern) ? StartsWithScore :
                    EF.Functions.Like(x.Name, containsPattern) ? ContainsScore :
                    SecondaryFieldScore
            })
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Name)
            .Take(limit)
            .ToListAsync(cancellationToken);

        return rows.Select(x => new GlobalSearchResultDto
        {
            Type = "Category",
            Id = x.Id,
            Title = x.Name,
            Subtitle = x.IsActive ? "Aktif kategori" : "Pasif kategori",
            Description = x.Description,
            Icon = "bi bi-tags",
            Url = canNavigate ? $"/Categories/Detail/{x.Id}" : null,
            BadgeText = x.IsActive ? "Aktif" : "Pasif",
            BadgeVariant = x.IsActive ? "success" : "neutral",
            SearchScore = x.Score
        }).ToList();
    }

    private async Task<IReadOnlyList<GlobalSearchResultDto>> SearchBrandsAsync(
        string query,
        int limit,
        bool canNavigate,
        CancellationToken cancellationToken)
    {
        var startsWithPattern = $"{query}%";
        var containsPattern = $"%{query}%";

        var rows = await _context.Brands
            .AsNoTracking()
            .Where(x =>
                x.Name == query ||
                EF.Functions.Like(x.Name, startsWithPattern) ||
                EF.Functions.Like(x.Name, containsPattern) ||
                (x.Description != null && EF.Functions.Like(x.Description, containsPattern)))
            .Select(x => new
            {
                x.Id,
                x.Name,
                x.Description,
                x.IsActive,
                Score =
                    x.Name == query ? ExactScore :
                    EF.Functions.Like(x.Name, startsWithPattern) ? StartsWithScore :
                    EF.Functions.Like(x.Name, containsPattern) ? ContainsScore :
                    SecondaryFieldScore
            })
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Name)
            .Take(limit)
            .ToListAsync(cancellationToken);

        return rows.Select(x => new GlobalSearchResultDto
        {
            Type = "Brand",
            Id = x.Id,
            Title = x.Name,
            Subtitle = x.IsActive ? "Aktif marka" : "Pasif marka",
            Description = x.Description,
            Icon = "bi bi-bookmark-star",
            Url = canNavigate ? $"/Brands/Detail/{x.Id}" : null,
            BadgeText = x.IsActive ? "Aktif" : "Pasif",
            BadgeVariant = x.IsActive ? "success" : "neutral",
            SearchScore = x.Score
        }).ToList();
    }

    private async Task<IReadOnlyList<GlobalSearchResultDto>> SearchSuppliersAsync(
        string query,
        int limit,
        bool canNavigate,
        CancellationToken cancellationToken)
    {
        var startsWithPattern = $"{query}%";
        var containsPattern = $"%{query}%";

        var rows = await _context.Suppliers
            .AsNoTracking()
            .Where(x =>
                x.CompanyName == query ||
                EF.Functions.Like(x.CompanyName, startsWithPattern) ||
                EF.Functions.Like(x.CompanyName, containsPattern) ||
                (x.ContactName != null && EF.Functions.Like(x.ContactName, containsPattern)) ||
                (x.Email != null && EF.Functions.Like(x.Email, containsPattern)) ||
                (x.Phone != null && EF.Functions.Like(x.Phone, containsPattern)) ||
                (x.TaxNumber != null && EF.Functions.Like(x.TaxNumber, containsPattern)))
            .Select(x => new
            {
                x.Id,
                x.CompanyName,
                x.ContactName,
                x.Email,
                x.TaxNumber,
                x.IsActive,
                Score =
                    x.CompanyName == query ? ExactScore :
                    EF.Functions.Like(x.CompanyName, startsWithPattern) ? StartsWithScore :
                    EF.Functions.Like(x.CompanyName, containsPattern) ? ContainsScore :
                    SecondaryFieldScore
            })
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.CompanyName)
            .Take(limit)
            .ToListAsync(cancellationToken);

        return rows.Select(x => new GlobalSearchResultDto
        {
            Type = "Supplier",
            Id = x.Id,
            Title = x.CompanyName,
            Subtitle = string.IsNullOrWhiteSpace(x.ContactName) ? "Tedarikci kaydi" : x.ContactName,
            Description = BuildSupplierDescription(x.Email, x.TaxNumber),
            Icon = "bi bi-truck",
            Url = canNavigate ? $"/Suppliers/Detail/{x.Id}" : null,
            BadgeText = x.IsActive ? "Aktif" : "Pasif",
            BadgeVariant = x.IsActive ? "success" : "neutral",
            SearchScore = x.Score
        }).ToList();
    }

    private async Task<IReadOnlyList<GlobalSearchResultDto>> SearchWarehousesAsync(
        string query,
        int limit,
        bool canNavigate,
        CancellationToken cancellationToken)
    {
        var startsWithPattern = $"{query}%";
        var containsPattern = $"%{query}%";

        var rows = await _context.Warehouses
            .AsNoTracking()
            .Where(x =>
                x.Code == query ||
                x.Name == query ||
                EF.Functions.Like(x.Code, startsWithPattern) ||
                EF.Functions.Like(x.Name, startsWithPattern) ||
                EF.Functions.Like(x.Code, containsPattern) ||
                EF.Functions.Like(x.Name, containsPattern) ||
                (x.Address != null && EF.Functions.Like(x.Address, containsPattern)))
            .Select(x => new
            {
                x.Id,
                x.Name,
                x.Code,
                x.Address,
                x.IsActive,
                Score =
                    x.Code == query || x.Name == query ? ExactScore :
                    EF.Functions.Like(x.Code, startsWithPattern) || EF.Functions.Like(x.Name, startsWithPattern) ? StartsWithScore :
                    EF.Functions.Like(x.Code, containsPattern) || EF.Functions.Like(x.Name, containsPattern) ? ContainsScore :
                    SecondaryFieldScore
            })
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Name)
            .Take(limit)
            .ToListAsync(cancellationToken);

        return rows.Select(x => new GlobalSearchResultDto
        {
            Type = "Warehouse",
            Id = x.Id,
            Title = x.Name,
            Subtitle = x.Code,
            Description = x.Address,
            Icon = "bi bi-building",
            Url = canNavigate ? $"/Warehouses/Detail/{x.Id}" : null,
            BadgeText = x.IsActive ? "Aktif" : "Pasif",
            BadgeVariant = x.IsActive ? "success" : "neutral",
            SearchScore = x.Score
        }).ToList();
    }

    private async Task<IReadOnlyList<GlobalSearchResultDto>> SearchStocksAsync(
        string query,
        int limit,
        bool canNavigate,
        CancellationToken cancellationToken)
    {
        var startsWithPattern = $"{query}%";
        var containsPattern = $"%{query}%";

        var rows = await _context.Stocks
            .AsNoTracking()
            .Where(x =>
                x.Product.SKU == query ||
                x.Product.Name == query ||
                EF.Functions.Like(x.Product.SKU, startsWithPattern) ||
                EF.Functions.Like(x.Product.Name, startsWithPattern) ||
                EF.Functions.Like(x.Product.SKU, containsPattern) ||
                EF.Functions.Like(x.Product.Name, containsPattern) ||
                EF.Functions.Like(x.Warehouse.Name, containsPattern))
            .Select(x => new
            {
                x.Id,
                ProductName = x.Product.Name,
                ProductSku = x.Product.SKU,
                WarehouseName = x.Warehouse.Name,
                x.Quantity,
                CriticalStockLevel = x.Product.CriticalStockLevel,
                Score =
                    x.Product.SKU == query || x.Product.Name == query ? ExactScore :
                    EF.Functions.Like(x.Product.SKU, startsWithPattern) || EF.Functions.Like(x.Product.Name, startsWithPattern) ? StartsWithScore :
                    EF.Functions.Like(x.Product.SKU, containsPattern) || EF.Functions.Like(x.Product.Name, containsPattern) ? ContainsScore :
                    SecondaryFieldScore
            })
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.ProductName)
            .Take(limit)
            .ToListAsync(cancellationToken);

        return rows.Select(x => new GlobalSearchResultDto
        {
            Type = "Stock",
            Id = x.Id,
            Title = x.ProductName,
            Subtitle = $"{x.ProductSku} • {x.WarehouseName}",
            Description = $"Miktar: {x.Quantity}",
            Icon = "bi bi-boxes",
            Url = canNavigate ? $"/Stocks/Detail/{x.Id}" : null,
            BadgeText = x.Quantity <= x.CriticalStockLevel ? "Kritik" : "Normal",
            BadgeVariant = x.Quantity <= x.CriticalStockLevel ? "warning" : "success",
            SearchScore = x.Score
        }).ToList();
    }

    private async Task<IReadOnlyList<GlobalSearchResultDto>> SearchOrdersAsync(
        string query,
        int limit,
        bool canNavigate,
        CancellationToken cancellationToken)
    {
        var startsWithPattern = $"{query}%";
        var containsPattern = $"%{query}%";

        var rows = await _context.Orders
            .AsNoTracking()
            .Where(x =>
                x.OrderNumber == query ||
                (x.PackageNumber != null && x.PackageNumber == query) ||
                EF.Functions.Like(x.OrderNumber, startsWithPattern) ||
                (x.PackageNumber != null && EF.Functions.Like(x.PackageNumber, startsWithPattern)) ||
                EF.Functions.Like(x.OrderNumber, containsPattern) ||
                (x.PackageNumber != null && EF.Functions.Like(x.PackageNumber, containsPattern)) ||
                EF.Functions.Like(x.Customer.FullName, containsPattern) ||
                (x.Customer.Email != null && EF.Functions.Like(x.Customer.Email, containsPattern)) ||
                (x.Customer.Phone != null && EF.Functions.Like(x.Customer.Phone, containsPattern)))
            .Select(x => new
            {
                x.Id,
                x.OrderNumber,
                x.PackageNumber,
                CustomerName = x.Customer.FullName,
                x.TotalAmount,
                x.Status,
                Score =
                    x.OrderNumber == query || (x.PackageNumber != null && x.PackageNumber == query) ? ExactScore :
                    EF.Functions.Like(x.OrderNumber, startsWithPattern) || (x.PackageNumber != null && EF.Functions.Like(x.PackageNumber, startsWithPattern)) ? StartsWithScore :
                    EF.Functions.Like(x.OrderNumber, containsPattern) || (x.PackageNumber != null && EF.Functions.Like(x.PackageNumber, containsPattern)) ? ContainsScore :
                    SecondaryFieldScore
            })
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.OrderNumber)
            .Take(limit)
            .ToListAsync(cancellationToken);

        return rows.Select(x => new GlobalSearchResultDto
        {
            Type = "Order",
            Id = x.Id,
            Title = x.OrderNumber,
            Subtitle = x.CustomerName,
            Description = string.IsNullOrWhiteSpace(x.PackageNumber)
                ? $"Toplam: {x.TotalAmount:N2} TL"
                : $"{x.PackageNumber} • {x.TotalAmount:N2} TL",
            Icon = "bi bi-bag-check",
            Url = canNavigate ? $"/Orders/Detail/{x.Id}" : null,
            BadgeText = OrderStatusWorkflow.GetDisplayName(x.Status),
            BadgeVariant = ResolveOrderBadgeVariant(x.Status),
            SearchScore = x.Score
        }).ToList();
    }

    private async Task<IReadOnlyList<GlobalSearchResultDto>> SearchReturnsAsync(
        string query,
        int limit,
        bool canNavigate,
        CancellationToken cancellationToken)
    {
        var startsWithPattern = $"{query}%";
        var containsPattern = $"%{query}%";

        var rows = await _context.ReturnHeaders
            .AsNoTracking()
            .Where(x =>
                x.ReturnNo == query ||
                EF.Functions.Like(x.ReturnNo, startsWithPattern) ||
                EF.Functions.Like(x.ReturnNo, containsPattern) ||
                EF.Functions.Like(x.Order.OrderNumber, containsPattern) ||
                EF.Functions.Like(x.Order.Customer.FullName, containsPattern))
            .Select(x => new
            {
                x.Id,
                x.ReturnNo,
                OrderNumber = x.Order.OrderNumber,
                CustomerName = x.Order.Customer.FullName,
                x.Status,
                Score =
                    x.ReturnNo == query ? ExactScore :
                    EF.Functions.Like(x.ReturnNo, startsWithPattern) ? StartsWithScore :
                    EF.Functions.Like(x.ReturnNo, containsPattern) ? ContainsScore :
                    SecondaryFieldScore
            })
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.ReturnNo)
            .Take(limit)
            .ToListAsync(cancellationToken);

        return rows.Select(x => new GlobalSearchResultDto
        {
            Type = "Return",
            Id = x.Id,
            Title = x.ReturnNo,
            Subtitle = $"{x.OrderNumber} • {x.CustomerName}",
            Description = "Iade kaydi",
            Icon = "bi bi-arrow-counterclockwise",
            Url = canNavigate ? $"/Returns/Detail/{x.Id}" : null,
            BadgeText = ReturnStatusWorkflow.GetDisplayName(x.Status),
            BadgeVariant = ResolveReturnBadgeVariant(x.Status),
            SearchScore = x.Score
        }).ToList();
    }

    private async Task<IReadOnlyList<GlobalSearchResultDto>> SearchStockMovementsAsync(
        string query,
        int limit,
        bool canNavigate,
        CancellationToken cancellationToken)
    {
        var startsWithPattern = $"{query}%";
        var containsPattern = $"%{query}%";

        var rows = await _context.StockMovements
            .AsNoTracking()
            .Where(x =>
                x.Product.SKU == query ||
                x.Product.Name == query ||
                (x.ReferenceNo != null && x.ReferenceNo == query) ||
                EF.Functions.Like(x.Product.SKU, startsWithPattern) ||
                EF.Functions.Like(x.Product.Name, startsWithPattern) ||
                (x.ReferenceNo != null && EF.Functions.Like(x.ReferenceNo, startsWithPattern)) ||
                EF.Functions.Like(x.Product.SKU, containsPattern) ||
                EF.Functions.Like(x.Product.Name, containsPattern) ||
                (x.ReferenceNo != null && EF.Functions.Like(x.ReferenceNo, containsPattern)) ||
                (x.Description != null && EF.Functions.Like(x.Description, containsPattern)))
            .Select(x => new
            {
                x.Id,
                ProductName = x.Product.Name,
                ProductSku = x.Product.SKU,
                WarehouseName = x.Warehouse.Name,
                x.ReferenceNo,
                x.Description,
                x.MovementType,
                x.MovementDate,
                Score =
                    x.Product.SKU == query || x.Product.Name == query || (x.ReferenceNo != null && x.ReferenceNo == query) ? ExactScore :
                    EF.Functions.Like(x.Product.SKU, startsWithPattern) || EF.Functions.Like(x.Product.Name, startsWithPattern) || (x.ReferenceNo != null && EF.Functions.Like(x.ReferenceNo, startsWithPattern)) ? StartsWithScore :
                    EF.Functions.Like(x.Product.SKU, containsPattern) || EF.Functions.Like(x.Product.Name, containsPattern) || (x.ReferenceNo != null && EF.Functions.Like(x.ReferenceNo, containsPattern)) ? ContainsScore :
                    SecondaryFieldScore
            })
            .OrderByDescending(x => x.Score)
            .ThenByDescending(x => x.MovementDate)
            .Take(limit)
            .ToListAsync(cancellationToken);

        return rows.Select(x => new GlobalSearchResultDto
        {
            Type = "StockMovement",
            Id = x.Id,
            Title = x.ProductName,
            Subtitle = $"{x.ProductSku} • {x.WarehouseName}",
            Description = string.IsNullOrWhiteSpace(x.ReferenceNo)
                ? StockMovementTypeDisplayHelper.GetDisplayName(x.MovementType)
                : $"{StockMovementTypeDisplayHelper.GetDisplayName(x.MovementType)} • {x.ReferenceNo}",
            Icon = "bi bi-arrow-left-right",
            Url = canNavigate ? $"/StockMovements/Detail/{x.Id}" : null,
            BadgeText = x.MovementDate.ToString("dd.MM.yyyy"),
            BadgeVariant = "info",
            SearchScore = x.Score
        }).ToList();
    }

    private async Task<IReadOnlyList<GlobalSearchResultDto>> SearchAuditLogsAsync(
        string query,
        int limit,
        CancellationToken cancellationToken)
    {
        var containsPattern = $"%{query}%";

        var rows = await _context.AuditLogs
            .AsNoTracking()
            .Where(x =>
                EF.Functions.Like(x.EntityName, containsPattern) ||
                EF.Functions.Like(x.Action, containsPattern) ||
                EF.Functions.Like(x.UserName, containsPattern) ||
                (x.AdditionalDataJson != null && EF.Functions.Like(x.AdditionalDataJson, containsPattern)))
            .OrderByDescending(x => x.TimestampUtc)
            .ThenByDescending(x => x.Id)
            .Take(limit)
            .Select(x => new
            {
                x.Id,
                x.EntityName,
                x.Action,
                x.UserName,
                x.TimestampUtc,
                x.Success
            })
            .ToListAsync(cancellationToken);

        return rows.Select(x => new GlobalSearchResultDto
        {
            Type = "Audit",
            Id = x.Id,
            Title = $"{x.EntityName} {x.Action}",
            Subtitle = x.UserName,
            Description = x.TimestampUtc.ToString("dd.MM.yyyy HH:mm"),
            Icon = "bi bi-shield-check",
            Url = $"/Audit/Detail/{x.Id}",
            BadgeText = x.Success ? "Basarili" : "Basarisiz",
            BadgeVariant = x.Success ? "success" : "danger",
            SearchScore = ContainsScore
        }).ToList();
    }

    private async Task<IReadOnlyList<GlobalSearchResultDto>> SearchNotificationsAsync(
        string query,
        int limit,
        int userId,
        CancellationToken cancellationToken)
    {
        if (userId <= 0)
        {
            return [];
        }

        var startsWithPattern = $"{query}%";
        var containsPattern = $"%{query}%";

        var rows = await _context.NotificationRecipients
            .AsNoTracking()
            .Include(x => x.Notification)
            .Where(x => x.ApplicationUserId == userId && !x.Notification.IsDeleted)
            .Where(x =>
                x.Notification.Title == query ||
                x.Notification.Message == query ||
                x.Notification.EntityType == query ||
                EF.Functions.Like(x.Notification.Title, startsWithPattern) ||
                EF.Functions.Like(x.Notification.Message, startsWithPattern) ||
                EF.Functions.Like(x.Notification.EntityType, startsWithPattern) ||
                EF.Functions.Like(x.Notification.Title, containsPattern) ||
                EF.Functions.Like(x.Notification.Message, containsPattern) ||
                EF.Functions.Like(x.Notification.EntityType, containsPattern) ||
                (x.Notification.CreatedBy != null && EF.Functions.Like(x.Notification.CreatedBy, containsPattern)) ||
                (x.Notification.Recipient != null && EF.Functions.Like(x.Notification.Recipient, containsPattern)))
            .Select(x => new
            {
                x.Id,
                x.Notification.Title,
                x.Notification.Message,
                x.Notification.EntityType,
                x.Notification.EntityId,
                x.Notification.Type,
                x.Notification.Priority,
                x.Notification.IsArchived,
                x.Notification.IsRead,
                x.Notification.CreatedDate,
                Score =
                    x.Notification.Title == query || x.Notification.Message == query || x.Notification.EntityType == query ? ExactScore :
                    EF.Functions.Like(x.Notification.Title, startsWithPattern) || EF.Functions.Like(x.Notification.Message, startsWithPattern) || EF.Functions.Like(x.Notification.EntityType, startsWithPattern) ? StartsWithScore :
                    EF.Functions.Like(x.Notification.Title, containsPattern) || EF.Functions.Like(x.Notification.Message, containsPattern) || EF.Functions.Like(x.Notification.EntityType, containsPattern) ? ContainsScore :
                    SecondaryFieldScore
            })
            .OrderByDescending(x => x.Score)
            .ThenByDescending(x => x.CreatedDate)
            .Take(limit)
            .ToListAsync(cancellationToken);

        return rows.Select(x => new GlobalSearchResultDto
        {
            Type = "Notification",
            Id = x.Id,
            Title = x.Title,
            Subtitle = NotificationDisplayHelper.GetTypeDisplayName(x.Type),
            Description = x.Message,
            Icon = NotificationDisplayHelper.GetTypeIcon(x.Type),
            Url = $"/Notifications/Detail/{x.Id}",
            BadgeText = NotificationDisplayHelper.GetStatusDisplayName(x.IsArchived ? NotificationStatus.Archived : x.IsRead ? NotificationStatus.Read : NotificationStatus.Unread),
            BadgeVariant = x.IsArchived ? "neutral" : x.IsRead ? "success" : "warning",
            SearchScore = x.Score
        }).ToList();
    }

    private async Task<IReadOnlyList<GlobalSearchResultDto>> SearchWorkflowsAsync(
        string query,
        int limit,
        string roleName,
        CancellationToken cancellationToken)
    {
        var containsPattern = $"%{query}%";
        var rows = await _context.WorkflowInstances
            .AsNoTracking()
            .Where(x =>
                EF.Functions.Like(x.EntityName, containsPattern) ||
                EF.Functions.Like(x.EntityDisplayName, containsPattern) ||
                EF.Functions.Like(x.CurrentStepKey, containsPattern))
            .Where(x => roleName == RoleConstants.Admin ||
                        x.WorkflowDefinition.Steps.Any(s => s.StepKey == x.CurrentStepKey && s.RequiredRole == roleName))
            .OrderByDescending(x => x.StartedAtUtc)
            .Take(limit)
            .Select(x => new
            {
                x.Id,
                x.EntityName,
                x.EntityId,
                x.EntityDisplayName,
                x.CurrentStepKey,
                x.Status,
                x.StartedAtUtc
            })
            .ToListAsync(cancellationToken);

        return rows.Select(x => new GlobalSearchResultDto
        {
            Type = "Workflow",
            Id = x.Id,
            Title = x.EntityDisplayName,
            Subtitle = $"{x.EntityName} / {x.CurrentStepKey}",
            Description = x.StartedAtUtc.ToString("dd.MM.yyyy HH:mm"),
            Icon = "bi bi-ui-checks-grid",
            Url = ResolveWorkflowEntityUrl(x.EntityName, x.EntityId),
            BadgeText = x.Status.ToString(),
            BadgeVariant = x.Status.ToString() == "Rejected" ? "danger" : "warning",
            SearchScore = ContainsScore
        }).ToList();
    }

    private static void AddGroup(
        ICollection<GlobalSearchGroupDto> groups,
        string key,
        string title,
        string icon,
        IReadOnlyList<GlobalSearchResultDto> results)
    {
        if (results.Count == 0)
        {
            return;
        }

        groups.Add(new GlobalSearchGroupDto
        {
            Key = key,
            Title = title,
            Icon = icon,
            Results = results
        });
    }

    private static IReadOnlyList<QuickActionDto> BuildQuickActions(string roleName)
    {
        return roleName switch
        {
            RoleConstants.Admin => BuildAdminQuickActions(),
            RoleConstants.Manager => BuildAdminOrManagerQuickActions(),
            RoleConstants.Warehouse =>
            [
                CreateQuickAction("new-purchase-order", "Yeni Satin Alma Siparisi", "Tedarik siparisini olusturun.", "bi bi-receipt", "/PurchaseOrders/Create"),
                CreateQuickAction("new-stock-movement", "Yeni Stok Hareketi", "Stok giris ve cikis hareketi kaydedin.", "bi bi-arrow-left-right", "/StockMovements/Create"),
                CreateQuickAction("stock-in", "Stok Girisi Yap", "Giris hareketini hizli baslatin.", "bi bi-box-arrow-in-down", "/StockMovements/Create?movementType=In"),
                CreateQuickAction("stock-import", "Stok Excel Ice Aktar", "Excel ile stok girisi veya duzeltme yukleyin.", "bi bi-file-earmark-arrow-up", "/Import/InitialStock"),
                CreateQuickAction("stock-export", "Mevcut Stoklari Excel'e Aktar", "Stoklari import formatinda disa aktarip duzenleyin.", "bi bi-file-earmark-arrow-down", "/Import/ExportCurrentStocksForImport"),
                CreateQuickAction("stocks", "Stoklar", "Stok kayitlarini inceleyin.", "bi bi-boxes", "/Stocks"),
                CreateQuickAction("purchase-orders", "Satin Alma Siparisleri", "Tedarik surecini izleyin.", "bi bi-receipt", "/PurchaseOrders"),
                CreateQuickAction("critical-stock-report", "Kritik Stok Raporu", "Esik altindaki kayitlari izleyin.", "bi bi-exclamation-triangle", "/Reports/CriticalStock"),
                CreateQuickAction("returns", "Iade Operasyonlari", "Iade akislarini yonetin.", "bi bi-arrow-counterclockwise", "/Returns")
            ],
            RoleConstants.Sales =>
            [
                CreateQuickAction("new-order", "Yeni Siparis", "Yeni siparis olusturun.", "bi bi-bag-plus", "/Orders/Create"),
                CreateQuickAction("new-return", "Yeni Iade", "Teslim edilmis siparis icin iade olusturun.", "bi bi-arrow-counterclockwise", "/Returns/Create"),
                CreateQuickAction("products", "Urunler", "Urun kataloguna gidin.", "bi bi-box-seam", "/Products"),
                CreateQuickAction("sales-report", "Satis Raporu", "Satis performansini inceleyin.", "bi bi-cash-coin", "/Reports/Sales"),
                CreateQuickAction("return-report", "Iade Raporu", "Iade trendlerini inceleyin.", "bi bi-arrow-counterclockwise", "/Reports/Returns")
            ],
            RoleConstants.Accounting =>
            [
                CreateQuickAction("sales-report", "Satis Raporu", "Satis performansini inceleyin.", "bi bi-cash-coin", "/Reports/Sales"),
                CreateQuickAction("return-report", "Iade Raporu", "Iade trendlerini inceleyin.", "bi bi-arrow-counterclockwise", "/Reports/Returns"),
                CreateQuickAction("product-performance", "Urun Performans Raporu", "Urun bazli ticari performansi izleyin.", "bi bi-graph-up-arrow", "/Reports/ProductPerformance"),
                CreateQuickAction("reports", "Raporlar", "Tum rapor modullerine gidin.", "bi bi-bar-chart-line", "/Reports")
            ],
            _ => []
        };
    }

    private static IReadOnlyList<QuickActionDto> BuildAdminOrManagerQuickActions()
    {
        return
        [
            CreateQuickAction("new-product", "Yeni Urun", "Yeni urun kaydi olusturun.", "bi bi-box-seam", "/Products/Create"),
            CreateQuickAction("new-order", "Yeni Siparis", "Yeni siparis olusturun.", "bi bi-bag-plus", "/Orders/Create"),
            CreateQuickAction("new-return", "Yeni Iade", "Yeni iade talebi olusturun.", "bi bi-arrow-counterclockwise", "/Returns/Create"),
            CreateQuickAction("new-purchase-order", "Yeni Satin Alma Siparisi", "Tedarik siparisi olusturun.", "bi bi-receipt", "/PurchaseOrders/Create"),
            CreateQuickAction("new-stock-movement", "Yeni Stok Hareketi", "Stok hareketi kaydedin.", "bi bi-arrow-left-right", "/StockMovements/Create"),
            CreateQuickAction("new-category", "Yeni Kategori", "Kategori kaydi ekleyin.", "bi bi-tags", "/Categories/Create"),
            CreateQuickAction("new-brand", "Yeni Marka", "Marka kaydi ekleyin.", "bi bi-bookmark-star", "/Brands/Create"),
            CreateQuickAction("new-supplier", "Yeni Tedarikci", "Tedarikci kaydi ekleyin.", "bi bi-truck", "/Suppliers/Create"),
            CreateQuickAction("new-warehouse", "Yeni Depo", "Depo kaydi ekleyin.", "bi bi-building", "/Warehouses/Create"),
            CreateQuickAction("product-import", "Urun Excel Ice Aktar", "Toplu urun verisini Excel ile yukleyin.", "bi bi-file-earmark-arrow-up", "/Import/Product"),
            CreateQuickAction("supplier-import", "Tedarikci Excel Ice Aktar", "Tedarikci verisini Excel ile yukleyin.", "bi bi-file-earmark-arrow-up", "/Import/Supplier"),
            CreateQuickAction("stock-import", "Stok Excel Ice Aktar", "Toplu stok girisi veya duzeltme yukleyin.", "bi bi-file-earmark-arrow-up", "/Import/InitialStock"),
            CreateQuickAction("product-export", "Urunleri Excel'e Aktar", "Urunleri import formatinda disa aktarip duzenleyin.", "bi bi-file-earmark-arrow-down", "/Import/ExportProductsForImport"),
            CreateQuickAction("stock-export", "Mevcut Stoklari Excel'e Aktar", "Stoklari import formatinda disa aktarip duzenleyin.", "bi bi-file-earmark-arrow-down", "/Import/ExportCurrentStocksForImport"),
            CreateQuickAction("purchase-orders", "Satin Alma Siparisleri", "Tedarik surecini izleyin.", "bi bi-receipt", "/PurchaseOrders"),
            CreateQuickAction("my-approvals", "Onaylarim", "Workflow onay kuyrugunu acin.", "bi bi-ui-checks-grid", "/MyApprovals"),
            CreateQuickAction("reports", "Raporlar", "Rapor modullerine gidin.", "bi bi-bar-chart-line", "/Reports")
        ];
    }

    private static IReadOnlyList<QuickActionDto> BuildAdminQuickActions()
    {
        var actions = BuildAdminOrManagerQuickActions().ToList();
        actions.Add(CreateQuickAction("audit", "Audit Merkezi", "Tum islem kayitlarini inceleyin.", "bi bi-shield-check", "/Audit"));
        return actions;
    }

    private static string? ResolveWorkflowEntityUrl(string entityName, int entityId)
    {
        return entityName switch
        {
            AuditEntities.PurchaseOrder => $"/PurchaseOrders/Detail/{entityId}",
            AuditEntities.Return => $"/Returns/Detail/{entityId}",
            AuditEntities.Stock => $"/Stocks/Detail/{entityId}",
            _ => "/MyApprovals"
        };
    }

    private static QuickActionDto CreateQuickAction(string key, string title, string description, string icon, string url)
    {
        return new QuickActionDto
        {
            Key = key,
            Title = title,
            Description = description,
            Icon = icon,
            Url = url
        };
    }

    private static string BuildSupplierDescription(string? email, string? taxNumber)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return string.IsNullOrWhiteSpace(taxNumber) ? "Tedarikci kaydi" : $"Vergi No: {taxNumber}";
        }

        return string.IsNullOrWhiteSpace(taxNumber)
            ? email
            : $"{email} • Vergi No: {taxNumber}";
    }

    private static string ResolveOrderBadgeVariant(OrderStatus status)
    {
        return OrderStatusWorkflow.Normalize(status) switch
        {
            OrderStatus.Delivered => "success",
            OrderStatus.Cancelled or OrderStatus.Returned => "danger",
            OrderStatus.New or OrderStatus.Preparing or OrderStatus.Packed => "warning",
            _ => "info"
        };
    }

    private static string ResolveReturnBadgeVariant(ReturnStatus status)
    {
        return ReturnStatusWorkflow.Normalize(status) switch
        {
            ReturnStatus.Pending => "warning",
            ReturnStatus.Approved or ReturnStatus.AddedToStock => "success",
            ReturnStatus.Rejected or ReturnStatus.Scrapped => "danger",
            _ => "neutral"
        };
    }

    private static string NormalizeRole(string? roleName)
    {
        return roleName switch
        {
            RoleConstants.Admin => RoleConstants.Admin,
            RoleConstants.Manager => RoleConstants.Manager,
            RoleConstants.Warehouse => RoleConstants.Warehouse,
            RoleConstants.Sales => RoleConstants.Sales,
            RoleConstants.Accounting => RoleConstants.Accounting,
            _ => string.Empty
        };
    }

    private static bool CanSearchProducts(string roleName) =>
        roleName is RoleConstants.Admin or RoleConstants.Manager or RoleConstants.Warehouse or RoleConstants.Sales;

    private static bool CanSearchCategories(string roleName) =>
        roleName is RoleConstants.Admin or RoleConstants.Manager or RoleConstants.Sales;

    private static bool CanSearchBrands(string roleName) =>
        roleName is RoleConstants.Admin or RoleConstants.Manager or RoleConstants.Sales;

    private static bool CanSearchSuppliers(string roleName) =>
        roleName is RoleConstants.Admin or RoleConstants.Manager or RoleConstants.Sales;

    private static bool CanSearchWarehouses(string roleName) =>
        roleName is RoleConstants.Admin or RoleConstants.Manager or RoleConstants.Warehouse;

    private static bool CanSearchStocks(string roleName) =>
        roleName is RoleConstants.Admin or RoleConstants.Manager or RoleConstants.Warehouse or RoleConstants.Sales;

    private static bool CanSearchOrders(string roleName) =>
        roleName is RoleConstants.Admin or RoleConstants.Manager or RoleConstants.Warehouse or RoleConstants.Sales or RoleConstants.Accounting;

    private static bool CanSearchReturns(string roleName) =>
        roleName is RoleConstants.Admin or RoleConstants.Manager or RoleConstants.Warehouse or RoleConstants.Sales or RoleConstants.Accounting;

    private static bool CanSearchStockMovements(string roleName) =>
        roleName is RoleConstants.Admin or RoleConstants.Manager or RoleConstants.Warehouse;

    private static bool CanSearchAuditLogs(string roleName) =>
        roleName is RoleConstants.Admin;

    private static bool CanSearchNotifications(string roleName) =>
        !string.IsNullOrWhiteSpace(roleName);

    private static bool CanOpenProducts(string roleName) =>
        roleName is RoleConstants.Admin or RoleConstants.Manager or RoleConstants.Warehouse or RoleConstants.Sales;

    private static bool CanOpenCategories(string roleName) =>
        roleName is RoleConstants.Admin or RoleConstants.Manager;

    private static bool CanOpenBrands(string roleName) =>
        roleName is RoleConstants.Admin or RoleConstants.Manager;

    private static bool CanOpenSuppliers(string roleName) =>
        roleName is RoleConstants.Admin or RoleConstants.Manager;

    private static bool CanOpenWarehouses(string roleName) =>
        roleName is RoleConstants.Admin or RoleConstants.Manager or RoleConstants.Warehouse;

    private static bool CanOpenStocks(string roleName) =>
        roleName is RoleConstants.Admin or RoleConstants.Manager or RoleConstants.Warehouse;

    private static bool CanOpenOrders(string roleName) =>
        roleName is RoleConstants.Admin or RoleConstants.Manager or RoleConstants.Sales;

    private static bool CanOpenReturns(string roleName) =>
        roleName is RoleConstants.Admin or RoleConstants.Manager or RoleConstants.Sales or RoleConstants.Warehouse;

    private static bool CanOpenStockMovements(string roleName) =>
        roleName is RoleConstants.Admin or RoleConstants.Manager or RoleConstants.Warehouse;
}
