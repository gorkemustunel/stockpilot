using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using StockPilot.Application.Orders;
using StockPilot.Application.Reports.Dtos;
using StockPilot.Application.Reports.Services;
using StockPilot.Application.Returns;
using StockPilot.Application.StockMovements;
using StockPilot.Domain.Entities;
using StockPilot.Domain.Enums;
using StockPilot.Infrastructure.Persistence;
using StockPilot.Shared.Models;

namespace StockPilot.Infrastructure.Services.Reports;

public class ReportService : IReportService
{
    private const int ExportRowLimit = 100000;
    private readonly AppDbContext _context;

    public ReportService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<ReportPageDto<SalesReportRowDto>> GetSalesReportAsync(ReportFilterDto filter)
    {
        filter = NormalizeFilter(filter);
        var baseQuery = BuildSalesOrderQuery(filter);
        var query = BuildSalesReportQuery(filter);
        var totalRecords = await baseQuery.CountAsync();
        var totalQuantity = await baseQuery
            .SelectMany(x => x.OrderItems)
            .SumAsync(x => (decimal?)x.Quantity) ?? 0m;
        var totalAmount = await baseQuery.SumAsync(x => (decimal?)x.TotalAmount) ?? 0m;
        var averageAmount = totalRecords == 0
            ? 0m
            : await baseQuery.AverageAsync(x => (decimal?)x.TotalAmount) ?? 0m;
        var summary = new ReportSummaryDto
        {
            TotalRecords = totalRecords,
            TotalQuantity = totalQuantity,
            TotalAmount = totalAmount,
            AverageAmount = averageAmount,
            SecondaryMetricTitle = "Ortalama Siparis Tutari",
            SecondaryMetricValue = averageAmount
        };

        var data = await ToPagedResultAsync(
            query.OrderByDescending(x => x.OrderDate).ThenByDescending(x => x.OrderId),
            filter.Page,
            filter.PageSize);

        return new ReportPageDto<SalesReportRowDto> { Data = data, Summary = summary, Filter = filter };
    }

    public async Task<ReportPageDto<StockReportRowDto>> GetStockReportAsync(ReportFilterDto filter)
    {
        filter = NormalizeFilter(filter);
        var query = BuildStockReportQuery(filter);
        var summary = new ReportSummaryDto
        {
            TotalRecords = await query.CountAsync(),
            TotalQuantity = await query.SumAsync(x => (decimal?)x.Quantity) ?? 0m,
            TotalAmount = await query.SumAsync(x => (decimal?)x.StockValue) ?? 0m,
            SecondaryMetricTitle = "Kritik Kayit Sayisi",
            SecondaryMetricValue = await query.SumAsync(x => (decimal?)(x.IsCritical ? 1 : 0)) ?? 0m
        };

        var data = await ToPagedResultAsync(
            query.OrderBy(x => x.ProductName).ThenBy(x => x.WarehouseName),
            filter.Page,
            filter.PageSize);

        return new ReportPageDto<StockReportRowDto> { Data = data, Summary = summary, Filter = filter };
    }

    public async Task<ReportPageDto<CriticalStockReportRowDto>> GetCriticalStockReportAsync(ReportFilterDto filter)
    {
        filter = NormalizeFilter(filter);
        var query = BuildCriticalStockReportQuery(filter);
        var summary = new ReportSummaryDto
        {
            TotalRecords = await query.CountAsync(),
            TotalQuantity = await query.SumAsync(x => (decimal?)x.Quantity) ?? 0m,
            TotalAmount = await query.SumAsync(x => (decimal?)x.ShortageAmount) ?? 0m,
            SecondaryMetricTitle = "Toplam Kritik Seviye",
            SecondaryMetricValue = await query.SumAsync(x => (decimal?)x.CriticalStockLevel) ?? 0m
        };

        var data = await ToPagedResultAsync(
            query.OrderByDescending(x => x.ShortageAmount).ThenBy(x => x.ProductName),
            filter.Page,
            filter.PageSize);

        return new ReportPageDto<CriticalStockReportRowDto> { Data = data, Summary = summary, Filter = filter };
    }

    public async Task<ReportPageDto<StockMovementReportRowDto>> GetStockMovementReportAsync(ReportFilterDto filter)
    {
        filter = NormalizeFilter(filter);
        var baseQuery = BuildStockMovementEntityQuery(filter);
        var query = BuildStockMovementReportQuery(filter);
        var summary = new ReportSummaryDto
        {
            TotalRecords = await baseQuery.CountAsync(),
            TotalQuantity = await baseQuery.SumAsync(x => (decimal?)(
                x.MovementType == StockMovementType.In || x.MovementType == StockMovementType.ReturnIn
                    ? x.Quantity
                    : 0)) ?? 0m,
            TotalAmount = await baseQuery.SumAsync(x => (decimal?)(
                x.MovementType == StockMovementType.Out || x.MovementType == StockMovementType.DamageOut
                    ? x.Quantity
                    : 0)) ?? 0m,
            SecondaryMetricTitle = "Net Etki",
            SecondaryMetricValue = await baseQuery.SumAsync(x => (decimal?)(
                x.MovementType == StockMovementType.In || x.MovementType == StockMovementType.ReturnIn
                    ? x.Quantity
                    : x.MovementType == StockMovementType.Out || x.MovementType == StockMovementType.DamageOut
                        ? -x.Quantity
                        : 0)) ?? 0m
        };

        var data = await ToPagedResultAsync(
            query.OrderByDescending(x => x.MovementDate).ThenByDescending(x => x.MovementId),
            filter.Page,
            filter.PageSize);

        return new ReportPageDto<StockMovementReportRowDto> { Data = data, Summary = summary, Filter = filter };
    }

    public async Task<ReportPageDto<ReturnReportRowDto>> GetReturnReportAsync(ReportFilterDto filter)
    {
        filter = NormalizeFilter(filter);
        var baseQuery = BuildReturnHeaderQuery(filter);
        var query = BuildReturnReportQuery(filter);
        var summary = new ReportSummaryDto
        {
            TotalRecords = await baseQuery.CountAsync(),
            TotalQuantity = await baseQuery
                .SelectMany(x => x.Items)
                .SumAsync(x => (decimal?)x.Quantity) ?? 0m,
            TotalAmount = await baseQuery
                .Where(x => x.Status == ReturnStatus.AddedToStock)
                .SelectMany(x => x.Items)
                .SumAsync(x => (decimal?)x.Quantity) ?? 0m,
            SecondaryMetricTitle = "Bekleyen Iade",
            SecondaryMetricValue = await baseQuery.CountAsync(x =>
                x.Status == ReturnStatus.Pending || x.Status == ReturnStatus.Approved)
        };

        var data = await ToPagedResultAsync(
            query.OrderByDescending(x => x.CreatedDate).ThenByDescending(x => x.ReturnHeaderId),
            filter.Page,
            filter.PageSize);

        return new ReportPageDto<ReturnReportRowDto> { Data = data, Summary = summary, Filter = filter };
    }

    public async Task<ReportPageDto<ProductPerformanceReportRowDto>> GetProductPerformanceReportAsync(ReportFilterDto filter)
    {
        filter = NormalizeFilter(filter);
        var query = BuildProductPerformanceReportQuery(filter);
        var totalRecords = await query.CountAsync();

        var summary = new ReportSummaryDto
        {
            TotalRecords = totalRecords,
            TotalQuantity = await BuildProductOrderItemsQuery(filter)
                .SumAsync(x => (decimal?)x.Quantity) ?? 0m,
            TotalAmount = await BuildProductOrderItemsQuery(filter)
                .SumAsync(x => (decimal?)x.LineTotal) ?? 0m,
            SecondaryMetricTitle = "Toplam Iade Adedi",
            SecondaryMetricValue = await BuildProductReturnItemsQuery(filter)
                .SumAsync(x => (decimal?)x.Quantity) ?? 0m
        };

        var data = await ToPagedResultAsync(
            query.OrderByDescending(x => x.GrossRevenue).ThenBy(x => x.ProductName),
            filter.Page,
            filter.PageSize);

        return new ReportPageDto<ProductPerformanceReportRowDto> { Data = data, Summary = summary, Filter = filter };
    }

    public async Task<byte[]> ExportSalesReportAsync(ReportFilterDto filter)
    {
        var rows = await GetExportRowsAsync(BuildSalesReportQuery(NormalizeExportFilter(filter)), "Satis raporu");
        return BuildWorkbook(
            "Satis Raporu",
            new[] { "Siparis No", "Tarih", "Musteri", "Durum", "Kalem", "Toplam Adet", "Toplam Tutar" },
            rows,
            (sheet, row, item) =>
            {
                sheet.Cell(row, 1).Value = item.OrderNumber;
                sheet.Cell(row, 2).Value = item.OrderDate;
                sheet.Cell(row, 3).Value = item.CustomerName;
                sheet.Cell(row, 4).Value = item.Status;
                sheet.Cell(row, 5).Value = item.ItemCount;
                sheet.Cell(row, 6).Value = item.TotalQuantity;
                sheet.Cell(row, 7).Value = item.TotalAmount;
            },
            dateColumns: [2],
            currencyColumns: [7]);
    }

    public async Task<byte[]> ExportStockReportAsync(ReportFilterDto filter)
    {
        var rows = await GetExportRowsAsync(BuildStockReportQuery(NormalizeExportFilter(filter)), "Stok raporu");
        return BuildWorkbook(
            "Stok Raporu",
            new[] { "SKU", "Urun", "Kategori", "Marka", "Tedarikci", "Depo", "Miktar", "Kritik Seviye", "Stok Degeri", "Durum" },
            rows,
            (sheet, row, item) =>
            {
                sheet.Cell(row, 1).Value = item.SKU;
                sheet.Cell(row, 2).Value = item.ProductName;
                sheet.Cell(row, 3).Value = item.CategoryName;
                sheet.Cell(row, 4).Value = item.BrandName;
                sheet.Cell(row, 5).Value = item.SupplierName;
                sheet.Cell(row, 6).Value = item.WarehouseName;
                sheet.Cell(row, 7).Value = item.Quantity;
                sheet.Cell(row, 8).Value = item.CriticalStockLevel;
                sheet.Cell(row, 9).Value = item.StockValue;
                sheet.Cell(row, 10).Value = item.IsCritical ? "Kritik" : "Normal";
            },
            currencyColumns: [9]);
    }

    public async Task<byte[]> ExportCriticalStockReportAsync(ReportFilterDto filter)
    {
        var rows = await GetExportRowsAsync(BuildCriticalStockReportQuery(NormalizeExportFilter(filter)), "Kritik stok raporu");
        return BuildWorkbook(
            "Kritik Stok Raporu",
            new[] { "SKU", "Urun", "Depo", "Mevcut", "Kritik Seviye", "Eksik Miktar" },
            rows,
            (sheet, row, item) =>
            {
                sheet.Cell(row, 1).Value = item.SKU;
                sheet.Cell(row, 2).Value = item.ProductName;
                sheet.Cell(row, 3).Value = item.WarehouseName;
                sheet.Cell(row, 4).Value = item.Quantity;
                sheet.Cell(row, 5).Value = item.CriticalStockLevel;
                sheet.Cell(row, 6).Value = item.ShortageAmount;
            });
    }

    public async Task<byte[]> ExportStockMovementReportAsync(ReportFilterDto filter)
    {
        var rows = await GetExportRowsAsync(BuildStockMovementReportQuery(NormalizeExportFilter(filter)), "Stok hareket raporu");
        return BuildWorkbook(
            "Stok Hareket Raporu",
            new[] { "Tarih", "SKU", "Urun", "Depo", "Tur", "Miktar", "Etki", "Referans", "Aciklama" },
            rows,
            (sheet, row, item) =>
            {
                sheet.Cell(row, 1).Value = item.MovementDate;
                sheet.Cell(row, 2).Value = item.SKU;
                sheet.Cell(row, 3).Value = item.ProductName;
                sheet.Cell(row, 4).Value = item.WarehouseName;
                sheet.Cell(row, 5).Value = item.MovementType;
                sheet.Cell(row, 6).Value = item.Quantity;
                sheet.Cell(row, 7).Value = item.SignedQuantity.HasValue ? item.SignedQuantity.Value.ToString("+#;-#;0") : "Duzeltme";
                sheet.Cell(row, 8).Value = item.ReferenceNo;
                sheet.Cell(row, 9).Value = item.Description;
            },
            dateColumns: [1]);
    }

    public async Task<byte[]> ExportReturnReportAsync(ReportFilterDto filter)
    {
        var rows = await GetExportRowsAsync(BuildReturnReportQuery(NormalizeExportFilter(filter)), "Iade raporu");
        return BuildWorkbook(
            "Iade Raporu",
            new[] { "Iade No", "Siparis No", "Musteri", "Durum", "Kalem", "Toplam Miktar", "Tarih" },
            rows,
            (sheet, row, item) =>
            {
                sheet.Cell(row, 1).Value = item.ReturnNo;
                sheet.Cell(row, 2).Value = item.OrderNumber;
                sheet.Cell(row, 3).Value = item.CustomerName;
                sheet.Cell(row, 4).Value = item.Status;
                sheet.Cell(row, 5).Value = item.ItemCount;
                sheet.Cell(row, 6).Value = item.TotalQuantity;
                sheet.Cell(row, 7).Value = item.CreatedDate;
            },
            dateColumns: [7]);
    }

    public async Task<byte[]> ExportProductPerformanceReportAsync(ReportFilterDto filter)
    {
        var rows = await GetExportRowsAsync(BuildProductPerformanceReportQuery(NormalizeExportFilter(filter)), "Urun performans raporu");
        return BuildWorkbook(
            "Urun Performans Raporu",
            new[] { "SKU", "Urun", "Kategori", "Marka", "Satilan Adet", "Iade Adedi", "Net Adet", "Brut Ciro", "Iade Orani" },
            rows,
            (sheet, row, item) =>
            {
                sheet.Cell(row, 1).Value = item.SKU;
                sheet.Cell(row, 2).Value = item.ProductName;
                sheet.Cell(row, 3).Value = item.CategoryName;
                sheet.Cell(row, 4).Value = item.BrandName;
                sheet.Cell(row, 5).Value = item.OrderedQuantity;
                sheet.Cell(row, 6).Value = item.ReturnedQuantity;
                sheet.Cell(row, 7).Value = item.NetQuantity;
                sheet.Cell(row, 8).Value = item.GrossRevenue;
                sheet.Cell(row, 9).Value = item.ReturnRate / 100m;
            },
            currencyColumns: [8],
            percentageColumns: [9]);
    }

    private IQueryable<Order> BuildSalesOrderQuery(ReportFilterDto filter)
    {
        var query = _context.Orders.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var searchTerm = filter.SearchTerm.Trim();
            query = query.Where(x =>
                x.OrderNumber.Contains(searchTerm) ||
                x.Customer.FullName.Contains(searchTerm));
        }

        if (filter.DateFrom.HasValue)
        {
            var from = filter.DateFrom.Value.Date;
            query = query.Where(x => x.OrderDate >= from);
        }

        if (filter.DateTo.HasValue)
        {
            var toExclusive = filter.DateTo.Value.Date.AddDays(1);
            query = query.Where(x => x.OrderDate < toExclusive);
        }

        if (filter.OrderStatus.HasValue)
        {
            query = query.Where(x => x.Status == filter.OrderStatus.Value);
        }

        if (filter.ProductId.HasValue)
        {
            query = query.Where(x => x.OrderItems.Any(i => i.ProductId == filter.ProductId.Value));
        }

        if (filter.CategoryId.HasValue)
        {
            query = query.Where(x => x.OrderItems.Any(i => i.Product.CategoryId == filter.CategoryId.Value));
        }

        if (filter.BrandId.HasValue)
        {
            query = query.Where(x => x.OrderItems.Any(i => i.Product.BrandId == filter.BrandId.Value));
        }

        if (filter.SupplierId.HasValue)
        {
            query = query.Where(x => x.OrderItems.Any(i => i.Product.SupplierId == filter.SupplierId.Value));
        }

        return query;
    }

    private IQueryable<SalesReportRowDto> BuildSalesReportQuery(ReportFilterDto filter)
    {
        return BuildSalesOrderQuery(filter).Select(x => new SalesReportRowDto
        {
            OrderId = x.Id,
            OrderNumber = x.OrderNumber,
            OrderDate = x.OrderDate,
            CustomerName = x.Customer.FullName,
            Status = OrderStatusWorkflow.GetDisplayName(x.Status),
            ItemCount = x.OrderItems.Count,
            TotalQuantity = x.OrderItems.Sum(i => (int?)i.Quantity) ?? 0,
            TotalAmount = x.TotalAmount
        });
    }

    private IQueryable<StockReportRowDto> BuildStockReportQuery(ReportFilterDto filter)
    {
        var query = _context.Stocks.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var searchTerm = filter.SearchTerm.Trim();
            query = query.Where(x =>
                x.Product.SKU.Contains(searchTerm) ||
                x.Product.Name.Contains(searchTerm));
        }

        if (filter.WarehouseId.HasValue)
        {
            query = query.Where(x => x.WarehouseId == filter.WarehouseId.Value);
        }

        if (filter.ProductId.HasValue)
        {
            query = query.Where(x => x.ProductId == filter.ProductId.Value);
        }

        if (filter.CategoryId.HasValue)
        {
            query = query.Where(x => x.Product.CategoryId == filter.CategoryId.Value);
        }

        if (filter.BrandId.HasValue)
        {
            query = query.Where(x => x.Product.BrandId == filter.BrandId.Value);
        }

        if (filter.SupplierId.HasValue)
        {
            query = query.Where(x => x.Product.SupplierId == filter.SupplierId.Value);
        }

        if (filter.IsCritical.HasValue)
        {
            query = filter.IsCritical.Value
                ? query.Where(x => x.Quantity <= x.Product.CriticalStockLevel)
                : query.Where(x => x.Quantity > x.Product.CriticalStockLevel);
        }

        return query.Select(x => new StockReportRowDto
        {
            StockId = x.Id,
            SKU = x.Product.SKU,
            ProductName = x.Product.Name,
            CategoryName = x.Product.Category.Name,
            BrandName = x.Product.Brand.Name,
            SupplierName = x.Product.Supplier.CompanyName,
            WarehouseName = x.Warehouse.Name,
            Quantity = x.Quantity,
            CriticalStockLevel = x.Product.CriticalStockLevel,
            IsCritical = x.Quantity <= x.Product.CriticalStockLevel,
            StockValue = x.Quantity * x.Product.PurchasePrice
        });
    }

    private IQueryable<CriticalStockReportRowDto> BuildCriticalStockReportQuery(ReportFilterDto filter)
    {
        var query = _context.Stocks
            .AsNoTracking()
            .Where(x => x.Quantity <= x.Product.CriticalStockLevel);

        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var searchTerm = filter.SearchTerm.Trim();
            query = query.Where(x =>
                x.Product.SKU.Contains(searchTerm) ||
                x.Product.Name.Contains(searchTerm));
        }

        if (filter.WarehouseId.HasValue)
        {
            query = query.Where(x => x.WarehouseId == filter.WarehouseId.Value);
        }

        if (filter.ProductId.HasValue)
        {
            query = query.Where(x => x.ProductId == filter.ProductId.Value);
        }

        if (filter.CategoryId.HasValue)
        {
            query = query.Where(x => x.Product.CategoryId == filter.CategoryId.Value);
        }

        if (filter.BrandId.HasValue)
        {
            query = query.Where(x => x.Product.BrandId == filter.BrandId.Value);
        }

        if (filter.SupplierId.HasValue)
        {
            query = query.Where(x => x.Product.SupplierId == filter.SupplierId.Value);
        }

        return query.Select(x => new CriticalStockReportRowDto
        {
            StockId = x.Id,
            SKU = x.Product.SKU,
            ProductName = x.Product.Name,
            WarehouseName = x.Warehouse.Name,
            Quantity = x.Quantity,
            CriticalStockLevel = x.Product.CriticalStockLevel,
            ShortageAmount = x.Product.CriticalStockLevel > x.Quantity
                ? x.Product.CriticalStockLevel - x.Quantity
                : 0
        });
    }

    private IQueryable<StockMovement> BuildStockMovementEntityQuery(ReportFilterDto filter)
    {
        var query = _context.StockMovements.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var searchTerm = filter.SearchTerm.Trim();
            query = query.Where(x =>
                x.Product.SKU.Contains(searchTerm) ||
                x.Product.Name.Contains(searchTerm) ||
                (x.ReferenceNo != null && x.ReferenceNo.Contains(searchTerm)) ||
                (x.Description != null && x.Description.Contains(searchTerm)));
        }

        if (filter.DateFrom.HasValue)
        {
            var from = filter.DateFrom.Value.Date;
            query = query.Where(x => x.MovementDate >= from);
        }

        if (filter.DateTo.HasValue)
        {
            var toExclusive = filter.DateTo.Value.Date.AddDays(1);
            query = query.Where(x => x.MovementDate < toExclusive);
        }

        if (filter.WarehouseId.HasValue)
        {
            query = query.Where(x => x.WarehouseId == filter.WarehouseId.Value);
        }

        if (filter.ProductId.HasValue)
        {
            query = query.Where(x => x.ProductId == filter.ProductId.Value);
        }

        if (filter.StockMovementType.HasValue)
        {
            query = query.Where(x => x.MovementType == filter.StockMovementType.Value);
        }

        return query;
    }

    private IQueryable<StockMovementReportRowDto> BuildStockMovementReportQuery(ReportFilterDto filter)
    {
        return BuildStockMovementEntityQuery(filter).Select(x => new StockMovementReportRowDto
        {
            MovementId = x.Id,
            MovementDate = x.MovementDate,
            SKU = x.Product.SKU,
            ProductName = x.Product.Name,
            WarehouseName = x.Warehouse.Name,
            MovementType = x.MovementType == StockMovementType.In
                ? "Stok Girisi"
                : x.MovementType == StockMovementType.Out
                    ? "Stok Cikisi"
                    : x.MovementType == StockMovementType.Adjustment
                        ? "Duzeltme"
                        : x.MovementType == StockMovementType.ReturnIn
                            ? "Iade Girisi"
                            : x.MovementType == StockMovementType.DamageOut
                                ? "Hasar Cikisi"
                                : x.MovementType.ToString(),
            Quantity = x.Quantity,
            SignedQuantity = x.SignedQuantity ?? (x.MovementType == StockMovementType.In || x.MovementType == StockMovementType.ReturnIn
                ? x.Quantity
                : x.MovementType == StockMovementType.Out || x.MovementType == StockMovementType.DamageOut
                    ? -x.Quantity
                    : (int?)null),
            PreviousQuantity = x.PreviousQuantity,
            NewQuantity = x.NewQuantity,
            ReferenceNo = x.ReferenceNo,
            Description = x.Description
        });
    }

    private IQueryable<ReturnHeader> BuildReturnHeaderQuery(ReportFilterDto filter)
    {
        var query = _context.ReturnHeaders.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var searchTerm = filter.SearchTerm.Trim();
            query = query.Where(x =>
                x.ReturnNo.Contains(searchTerm) ||
                x.Order.OrderNumber.Contains(searchTerm) ||
                x.Order.Customer.FullName.Contains(searchTerm));
        }

        if (filter.DateFrom.HasValue)
        {
            var from = filter.DateFrom.Value.Date;
            query = query.Where(x => x.CreatedDate >= from);
        }

        if (filter.DateTo.HasValue)
        {
            var toExclusive = filter.DateTo.Value.Date.AddDays(1);
            query = query.Where(x => x.CreatedDate < toExclusive);
        }

        if (filter.ReturnStatus.HasValue)
        {
            query = query.Where(x => x.Status == filter.ReturnStatus.Value);
        }

        if (filter.ProductId.HasValue)
        {
            query = query.Where(x => x.Items.Any(i => i.ProductId == filter.ProductId.Value));
        }

        return query;
    }

    private IQueryable<ReturnReportRowDto> BuildReturnReportQuery(ReportFilterDto filter)
    {
        return BuildReturnHeaderQuery(filter).Select(x => new ReturnReportRowDto
        {
            ReturnHeaderId = x.Id,
            ReturnNo = x.ReturnNo,
            OrderNumber = x.Order.OrderNumber,
            CustomerName = x.Order.Customer.FullName,
            Status = ReturnStatusWorkflow.GetDisplayName(x.Status),
            ItemCount = x.Items.Count,
            TotalQuantity = x.Items.Sum(i => (int?)i.Quantity) ?? 0,
            CreatedDate = x.CreatedDate
        });
    }

    private IQueryable<ProductPerformanceReportRowDto> BuildProductPerformanceReportQuery(ReportFilterDto filter)
    {
        var query = _context.Products.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var searchTerm = filter.SearchTerm.Trim();
            query = query.Where(x =>
                x.SKU.Contains(searchTerm) ||
                x.Name.Contains(searchTerm));
        }

        if (filter.ProductId.HasValue)
        {
            query = query.Where(x => x.Id == filter.ProductId.Value);
        }

        if (filter.CategoryId.HasValue)
        {
            query = query.Where(x => x.CategoryId == filter.CategoryId.Value);
        }

        if (filter.BrandId.HasValue)
        {
            query = query.Where(x => x.BrandId == filter.BrandId.Value);
        }

        if (filter.SupplierId.HasValue)
        {
            query = query.Where(x => x.SupplierId == filter.SupplierId.Value);
        }

        var from = filter.DateFrom?.Date;
        var toExclusive = filter.DateTo?.Date.AddDays(1);

        var projected = query.Select(x => new ProductPerformanceReportRowDto
        {
            ProductId = x.Id,
            SKU = x.SKU,
            ProductName = x.Name,
            CategoryName = x.Category.Name,
            BrandName = x.Brand.Name,
            OrderedQuantity = x.OrderItems
                .Where(i =>
                    i.Order.Status != OrderStatus.Cancelled &&
                    (!from.HasValue || i.Order.OrderDate >= from.Value) &&
                    (!toExclusive.HasValue || i.Order.OrderDate < toExclusive.Value))
                .Sum(i => (int?)i.Quantity) ?? 0,
            ReturnedQuantity = x.ReturnItems
                .Where(i =>
                    i.ReturnHeader.Status != ReturnStatus.Rejected &&
                    (!from.HasValue || i.OrderItem.Order.OrderDate >= from.Value) &&
                    (!toExclusive.HasValue || i.OrderItem.Order.OrderDate < toExclusive.Value))
                .Sum(i => (int?)i.Quantity) ?? 0,
            GrossRevenue = x.OrderItems
                .Where(i =>
                    i.Order.Status != OrderStatus.Cancelled &&
                    (!from.HasValue || i.Order.OrderDate >= from.Value) &&
                    (!toExclusive.HasValue || i.Order.OrderDate < toExclusive.Value))
                .Sum(i => (decimal?)i.LineTotal) ?? 0m
        });

        return projected
            .Where(x => x.OrderedQuantity > 0 || x.ReturnedQuantity > 0 || x.GrossRevenue > 0)
            .Select(x => new ProductPerformanceReportRowDto
            {
                ProductId = x.ProductId,
                SKU = x.SKU,
                ProductName = x.ProductName,
                CategoryName = x.CategoryName,
                BrandName = x.BrandName,
                OrderedQuantity = x.OrderedQuantity,
                ReturnedQuantity = x.ReturnedQuantity,
                NetQuantity = x.OrderedQuantity - x.ReturnedQuantity,
                GrossRevenue = x.GrossRevenue,
                ReturnRate = x.OrderedQuantity == 0 ? 0m : (decimal)x.ReturnedQuantity / x.OrderedQuantity * 100m
            });
    }

    private IQueryable<OrderItem> BuildProductOrderItemsQuery(ReportFilterDto filter)
    {
        var query = _context.OrderItems
            .AsNoTracking()
            .Where(x => x.Order.Status != OrderStatus.Cancelled);

        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var searchTerm = filter.SearchTerm.Trim();
            query = query.Where(x =>
                x.Product.SKU.Contains(searchTerm) ||
                x.Product.Name.Contains(searchTerm));
        }

        if (filter.DateFrom.HasValue)
        {
            var from = filter.DateFrom.Value.Date;
            query = query.Where(x => x.Order.OrderDate >= from);
        }

        if (filter.DateTo.HasValue)
        {
            var toExclusive = filter.DateTo.Value.Date.AddDays(1);
            query = query.Where(x => x.Order.OrderDate < toExclusive);
        }

        if (filter.ProductId.HasValue)
        {
            query = query.Where(x => x.ProductId == filter.ProductId.Value);
        }

        if (filter.CategoryId.HasValue)
        {
            query = query.Where(x => x.Product.CategoryId == filter.CategoryId.Value);
        }

        if (filter.BrandId.HasValue)
        {
            query = query.Where(x => x.Product.BrandId == filter.BrandId.Value);
        }

        if (filter.SupplierId.HasValue)
        {
            query = query.Where(x => x.Product.SupplierId == filter.SupplierId.Value);
        }

        return query;
    }

    private IQueryable<ReturnItem> BuildProductReturnItemsQuery(ReportFilterDto filter)
    {
        var query = _context.ReturnItems
            .AsNoTracking()
            .Where(x => x.ReturnHeader.Status != ReturnStatus.Rejected);

        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var searchTerm = filter.SearchTerm.Trim();
            query = query.Where(x =>
                x.Product.SKU.Contains(searchTerm) ||
                x.Product.Name.Contains(searchTerm));
        }

        if (filter.DateFrom.HasValue)
        {
            var from = filter.DateFrom.Value.Date;
            query = query.Where(x => x.OrderItem.Order.OrderDate >= from);
        }

        if (filter.DateTo.HasValue)
        {
            var toExclusive = filter.DateTo.Value.Date.AddDays(1);
            query = query.Where(x => x.OrderItem.Order.OrderDate < toExclusive);
        }

        if (filter.ProductId.HasValue)
        {
            query = query.Where(x => x.ProductId == filter.ProductId.Value);
        }

        if (filter.CategoryId.HasValue)
        {
            query = query.Where(x => x.Product.CategoryId == filter.CategoryId.Value);
        }

        if (filter.BrandId.HasValue)
        {
            query = query.Where(x => x.Product.BrandId == filter.BrandId.Value);
        }

        if (filter.SupplierId.HasValue)
        {
            query = query.Where(x => x.Product.SupplierId == filter.SupplierId.Value);
        }

        return query;
    }

    private static ReportFilterDto NormalizeFilter(ReportFilterDto? filter)
    {
        filter ??= new ReportFilterDto();
        return new ReportFilterDto
        {
            SearchTerm = filter.SearchTerm,
            DateFrom = filter.DateFrom,
            DateTo = filter.DateTo,
            WarehouseId = filter.WarehouseId,
            ProductId = filter.ProductId,
            CategoryId = filter.CategoryId,
            BrandId = filter.BrandId,
            SupplierId = filter.SupplierId,
            OrderStatus = filter.OrderStatus,
            ReturnStatus = filter.ReturnStatus,
            StockMovementType = filter.StockMovementType,
            IsCritical = filter.IsCritical,
            Page = filter.Page <= 0 ? 1 : filter.Page,
            PageSize = filter.PageSize <= 0 ? 25 : filter.PageSize
        };
    }

    private static ReportFilterDto NormalizeExportFilter(ReportFilterDto? filter)
    {
        var normalized = NormalizeFilter(filter);
        normalized.Page = 1;
        normalized.PageSize = ExportRowLimit;
        return normalized;
    }

    private static async Task<PagedResult<T>> ToPagedResultAsync<T>(IQueryable<T> query, int page, int pageSize)
    {
        var totalCount = await query.CountAsync();
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return new PagedResult<T>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = totalCount == 0 ? 1 : (int)Math.Ceiling(totalCount / (double)pageSize)
        };
    }

    private static byte[] BuildWorkbook<T>(
        string sheetName,
        IReadOnlyList<string> headers,
        IReadOnlyList<T> rows,
        Action<IXLWorksheet, int, T> writer,
        IReadOnlyCollection<int>? dateColumns = null,
        IReadOnlyCollection<int>? currencyColumns = null,
        IReadOnlyCollection<int>? percentageColumns = null)
    {
        using var workbook = new XLWorkbook();
        var worksheet = workbook.Worksheets.Add(sheetName);

        for (var column = 0; column < headers.Count; column++)
        {
            worksheet.Cell(1, column + 1).Value = headers[column];
        }

        var headerRange = worksheet.Range(1, 1, 1, headers.Count);
        headerRange.Style.Font.Bold = true;
        headerRange.Style.Fill.BackgroundColor = XLColor.FromHtml("#E2E8F0");

        for (var rowIndex = 0; rowIndex < rows.Count; rowIndex++)
        {
            writer(worksheet, rowIndex + 2, rows[rowIndex]);
        }

        worksheet.SheetView.FreezeRows(1);
        worksheet.RangeUsed()?.SetAutoFilter();

        if (dateColumns is not null)
        {
            foreach (var column in dateColumns)
            {
                worksheet.Column(column).Style.DateFormat.Format = "dd.MM.yyyy HH:mm";
            }
        }

        if (currencyColumns is not null)
        {
            foreach (var column in currencyColumns)
            {
                worksheet.Column(column).Style.NumberFormat.Format = "#,##0.00";
            }
        }

        if (percentageColumns is not null)
        {
            foreach (var column in percentageColumns)
            {
                worksheet.Column(column).Style.NumberFormat.Format = "0.00%";
            }
        }

        worksheet.Columns().AdjustToContents();

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static async Task<IReadOnlyList<T>> GetExportRowsAsync<T>(IQueryable<T> query, string reportName)
    {
        var totalRows = await query.LongCountAsync();
        if (totalRows > ExportRowLimit)
        {
            throw new InvalidOperationException($"{reportName} icin indirilebilir satir limiti asildi. Lutfen filtreleri daraltip tekrar deneyin.");
        }

        return await query.ToListAsync();
    }
}
