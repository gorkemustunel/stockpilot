using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StockPilot.Application.BackgroundJobs.Services;
using StockPilot.Application.Authentication.Services;
using StockPilot.Application.Common.Models;
using StockPilot.Application.Dashboard.Services;
using StockPilot.Application.Audits.Services;
using StockPilot.Application.Common.Services;
using StockPilot.Application.GlobalSearch.Services;
using StockPilot.Application.Notifications.Services;
using StockPilot.Application.Imports.Services;
using StockPilot.Application.Brands.Services;
using StockPilot.Application.Categories.Services;
using StockPilot.Application.Orders.Services;
using StockPilot.Application.PurchaseOrders.Services;
using StockPilot.Application.Products.Services;
using StockPilot.Application.Reports.Services;
using StockPilot.Application.Settings.Services;
using StockPilot.Application.Returns.Services;
using StockPilot.Application.StatusHistories.Services;
using StockPilot.Application.InventoryForecasts.Services;
using StockPilot.Application.Stocks.Services;
using StockPilot.Application.StockMovements.Services;
using StockPilot.Application.Suppliers.Services;
using StockPilot.Application.Warehouses.Services;
using StockPilot.Application.Workflows.Services;
using StockPilot.Infrastructure.Persistence;
using StockPilot.Infrastructure.Services.BackgroundJobs;
using StockPilot.Infrastructure.Services.Authentication;
using StockPilot.Infrastructure.Services.Brands;
using StockPilot.Infrastructure.Services.Audits;
using StockPilot.Infrastructure.Services.Common;
using StockPilot.Infrastructure.Services.Dashboard;
using StockPilot.Infrastructure.Services.InventoryForecasts;
using StockPilot.Infrastructure.Services.GlobalSearch;
using StockPilot.Infrastructure.Services.Imports;
using StockPilot.Infrastructure.Services.Categories;
using StockPilot.Infrastructure.Services.Orders;
using StockPilot.Infrastructure.Services.PurchaseOrders;
using StockPilot.Infrastructure.Services.Notifications;
using StockPilot.Infrastructure.Services.Products;
using StockPilot.Infrastructure.Services.Reports;
using StockPilot.Infrastructure.Services.Settings;
using StockPilot.Infrastructure.Services.Returns;
using StockPilot.Infrastructure.Services.StatusHistories;
using StockPilot.Infrastructure.Services.Stocks;
using StockPilot.Infrastructure.Services.StockMovements;
using StockPilot.Infrastructure.Services.Suppliers;
using StockPilot.Infrastructure.Services.Warehouses;
using StockPilot.Infrastructure.Services.Workflows;

namespace StockPilot.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<AppDbContext>(options =>
            options.UseSqlServer(configuration.GetConnectionString("DefaultConnection")));
        services.Configure<CacheOptionsDto>(configuration.GetSection("Cache"));
        services.Configure<ForecastOptionsDto>(configuration.GetSection("Forecast"));
        services.AddSingleton<MemoryCacheService>();
        services.AddSingleton<RedisCacheService>();
        services.AddSingleton<ICacheService, HybridCacheService>();
        services.AddSingleton<ICacheInvalidationService, CacheInvalidationService>();
        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<IBackgroundJobMonitoringService, BackgroundJobMonitoringService>();
        services.AddScoped<CriticalStockControlJob>();
        services.AddScoped<WorkflowReminderJob>();
        services.AddScoped<WeeklyKpiSnapshotJob>();
        services.AddScoped<AuditCleanupJob>();
        services.AddScoped<NotificationCleanupJob>();
        services.AddScoped<DashboardCacheRefreshJob>();
        services.AddScoped<ForecastRefreshJob>();
        services.AddScoped<IBackgroundJobScheduler, HangfireBackgroundJobScheduler>();
        services.AddScoped<IAuthTokenService, JwtAuthTokenService>();
        services.AddScoped<ICurrentUserService, CurrentUserService>();
        services.AddScoped<IBusinessInsightService, BusinessInsightService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IGlobalSearchService, GlobalSearchService>();
        services.AddMemoryCache();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<IBrandService, BrandService>();
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<IExcelImportService, ExcelImportService>();
        services.AddScoped<IOrderService, OrderService>();
        services.AddScoped<IPurchaseOrderService, PurchaseOrderService>();
        services.AddScoped<IOrderReturnService, OrderReturnService>();
        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<ICompanySettingService, CompanySettingService>();
        services.AddScoped<IInventoryForecastService, InventoryForecastService>();
        services.AddScoped<IStatusHistoryService, StatusHistoryService>();
        services.AddScoped<IStockService, StockService>();
        services.AddScoped<IStockMovementService, StockMovementService>();
        services.AddScoped<ISupplierService, SupplierService>();
        services.AddScoped<IWarehouseService, WarehouseService>();
        services.AddScoped<IWorkflowService, WorkflowService>();

        return services;
    }
}
