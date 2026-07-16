using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StockPilot.Application.Common.Models;
using StockPilot.Application.Common.Services;
using StockPilot.Application.Orders;
using StockPilot.Application.Orders.Dtos;
using StockPilot.Application.Orders.Services;
using StockPilot.Application.PurchaseOrders;
using StockPilot.Application.PurchaseOrders.Dtos;
using StockPilot.Application.PurchaseOrders.Services;
using StockPilot.Application.Returns;
using StockPilot.Application.Returns.Dtos;
using StockPilot.Application.Returns.Services;
using StockPilot.Application.Notifications.Dtos;
using StockPilot.Application.Notifications.Services;
using StockPilot.Application.StatusHistories.Services;
using StockPilot.Application.StockMovements.Dtos;
using StockPilot.Application.StockMovements.Services;
using StockPilot.Domain.Entities;
using StockPilot.Domain.Enums;
using StockPilot.Domain.Identity;
using StockPilot.Infrastructure.Persistence;
using StockPilot.Infrastructure.Services.Audits;
using StockPilot.Infrastructure.Services.Common;
using StockPilot.Infrastructure.Services.PurchaseOrders;
using StockPilot.Infrastructure.Services.Returns;
using StockPilot.Infrastructure.Services.StatusHistories;
using StockPilot.Infrastructure.Services.StockMovements;
using StockPilot.Infrastructure.Services.Workflows;
using StockPilot.Infrastructure.Services.Orders;
using StockPilot.Shared.Constants;
using StockPilot.Shared.Models;
using Xunit;

namespace StockPilot.Tests.StatusHistory;

public class StatusHistoryFoundationTests
{
    [Fact]
    public async Task OrderStatusChange_ShouldWriteHistory()
    {
        await using var harness = await StatusHistoryTestHarness.CreateAsync();

        var result = await harness.CreateOrderService().ChangeStatusAsync(new ChangeOrderStatusDto
        {
            OrderId = harness.OrderId,
            NewStatus = OrderStatus.Preparing.ToString()
        });

        Assert.True(result.Succeeded);

        await using var context = harness.CreateDbContext();
        var history = await context.OrderStatusHistories
            .AsNoTracking()
            .Where(x => x.EntityId == harness.OrderId)
            .SingleAsync();

        Assert.Equal("Draft", history.OldStatus);
        Assert.Equal("Preparing", history.NewStatus);
        Assert.Equal(harness.CurrentUserName, history.ChangedByUserName);
    }

    [Fact]
    public async Task InvalidOrderTransition_ShouldNotWriteHistory()
    {
        await using var harness = await StatusHistoryTestHarness.CreateAsync();

        var result = await harness.CreateOrderService().ChangeStatusAsync(new ChangeOrderStatusDto
        {
            OrderId = harness.OrderId,
            NewStatus = OrderStatus.Delivered.ToString()
        });

        Assert.False(result.Succeeded);

        await using var context = harness.CreateDbContext();
        var historyCount = await context.OrderStatusHistories.CountAsync(x => x.EntityId == harness.OrderId);

        Assert.Equal(0, historyCount);
    }

    [Fact]
    public async Task ReturnStatusChange_ShouldWriteHistory()
    {
        await using var harness = await StatusHistoryTestHarness.CreateAsync();

        var result = await harness.CreateReturnService().ChangeStatusAsync(new ChangeReturnStatusDto
        {
            ReturnHeaderId = harness.ReturnHeaderId,
            NewStatus = ReturnStatus.Approved
        });

        Assert.True(result.Succeeded);

        await using var context = harness.CreateDbContext();
        var history = await context.ReturnStatusHistories
            .AsNoTracking()
            .Where(x => x.EntityId == harness.ReturnHeaderId)
            .SingleAsync();

        Assert.Equal("Pending", history.OldStatus);
        Assert.Equal("Approved", history.NewStatus);
        Assert.Equal(harness.CurrentUserName, history.ChangedByUserName);
    }

    [Fact]
    public async Task PurchaseOrderRollback_ShouldNotWriteHistory()
    {
        await using var harness = await StatusHistoryTestHarness.CreateAsync();

        var result = await harness.CreatePurchaseOrderService(failingReceipt: true).ChangeStatusAsync(new ChangePurchaseOrderStatusDto
        {
            PurchaseOrderId = harness.PurchaseOrderId,
            NewStatus = PurchaseOrderStatus.Received.ToString()
        });

        Assert.False(result.Succeeded);

        await using var context = harness.CreateDbContext();
        var historyCount = await context.PurchaseOrderStatusHistories.CountAsync(x => x.EntityId == harness.PurchaseOrderId);

        Assert.Equal(0, historyCount);
    }

    private sealed class StatusHistoryTestHarness : IAsyncDisposable
    {
        private readonly string _databaseName;
        private readonly string _connectionString;
        private readonly DefaultHttpContext _httpContext;

        private StatusHistoryTestHarness(string databaseName, string connectionString)
        {
            _databaseName = databaseName;
            _connectionString = connectionString;
            _httpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, "1"),
                    new Claim(ClaimTypes.Role, RoleConstants.Manager)
                ], "TestAuth"))
            };
        }

        public int OrderId { get; private set; }
        public int ReturnHeaderId { get; private set; }
        public int PurchaseOrderId { get; private set; }
        public string CurrentUserName { get; } = "Test User";
        public int SupplierId { get; private set; }
        public int WarehouseId { get; private set; }
        public int ProductId { get; private set; }

        public static async Task<StatusHistoryTestHarness> CreateAsync()
        {
            var builder = new SqlConnectionStringBuilder("Server=localhost\\SQLEXPRESS;Database=master;Trusted_Connection=True;TrustServerCertificate=True;");
            var databaseName = $"StockPilotStatusHistoryTests_{Guid.NewGuid():N}";
            var connectionString = new SqlConnectionStringBuilder(builder.ConnectionString)
            {
                InitialCatalog = databaseName
            }.ConnectionString;

            var harness = new StatusHistoryTestHarness(databaseName, connectionString);
            await harness.InitializeAsync();
            return harness;
        }

        public AppDbContext CreateDbContext()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlServer(_connectionString)
                .Options;

            return new AppDbContext(options);
        }

        public IOrderService CreateOrderService()
        {
            var context = CreateDbContext();
            var httpContextAccessor = new HttpContextAccessor { HttpContext = _httpContext };
            var auditService = new AuditService(context, httpContextAccessor);
            var workflowService = new WorkflowService(context, httpContextAccessor, auditService, new ServiceCollection().BuildServiceProvider());
            var currentUserService = new FixedCurrentUserService(CurrentUserName);
            var statusHistoryService = new StatusHistoryService(context, currentUserService);
            return new OrderService(context, new FakeStockMovementService(), auditService, statusHistoryService);
        }

        public IOrderReturnService CreateReturnService()
        {
            var context = CreateDbContext();
            var httpContextAccessor = new HttpContextAccessor { HttpContext = _httpContext };
            var auditService = new AuditService(context, httpContextAccessor);
            var workflowService = new WorkflowService(context, httpContextAccessor, auditService, new ServiceCollection().BuildServiceProvider());
            var currentUserService = new FixedCurrentUserService(CurrentUserName);
            var statusHistoryService = new StatusHistoryService(context, currentUserService);
            return new OrderReturnService(context, httpContextAccessor, new FakeStockMovementService(), auditService, new FakeNotificationService(), workflowService, statusHistoryService);
        }

        public IPurchaseOrderService CreatePurchaseOrderService(bool failingReceipt = false)
        {
            var context = CreateDbContext();
            var httpContextAccessor = new HttpContextAccessor { HttpContext = _httpContext };
            var auditService = new AuditService(context, httpContextAccessor);
            var workflowService = new WorkflowService(context, httpContextAccessor, auditService, new ServiceCollection().BuildServiceProvider());
            var currentUserService = new FixedCurrentUserService(CurrentUserName);
            var statusHistoryService = new StatusHistoryService(context, currentUserService);
            var stockMovementService = new FakeStockMovementService(failingReceipt);
            return new PurchaseOrderService(context, httpContextAccessor, stockMovementService, auditService, new FakeNotificationService(), workflowService, statusHistoryService);
        }

        private async Task InitializeAsync()
        {
            await using (var context = CreateDbContext())
            {
                await context.Database.MigrateAsync();

                var category = new Category
                {
                    Name = "Status History Category",
                    IsActive = true,
                    CreatedDate = DateTime.UtcNow
                };

                var brand = new Brand
                {
                    Name = "Status History Brand",
                    IsActive = true,
                    CreatedDate = DateTime.UtcNow
                };

                var supplier = new Supplier
                {
                    CompanyName = "Status History Supplier",
                    ContactName = "Contact",
                    IsActive = true,
                    CreatedDate = DateTime.UtcNow
                };

                var warehouse = new Warehouse
                {
                    Name = "Status History Warehouse",
                    Code = $"ST-{Guid.NewGuid():N}"[..12],
                    IsActive = true,
                    CreatedDate = DateTime.UtcNow
                };

                var shelf = new Shelf
                {
                    Code = "GENEL",
                    Description = "General shelf",
                    Warehouse = warehouse,
                    IsActive = true,
                    CreatedDate = DateTime.UtcNow
                };

                var product = new Product
                {
                    SKU = "STH-001",
                    Barcode = "8690000001001",
                    Name = "Status History Product",
                    Category = category,
                    Brand = brand,
                    Supplier = supplier,
                    PurchasePrice = 10,
                    SalePrice = 15,
                    VatRate = 20,
                    CriticalStockLevel = 1,
                    IsActive = true,
                    CreatedDate = DateTime.UtcNow
                };

                var customer = new Customer
                {
                    FullName = "Status History Customer",
                    CreatedDate = DateTime.UtcNow
                };

                var cargo = new CargoCompany
                {
                    Name = "Status History Cargo",
                    IsActive = true,
                    CreatedDate = DateTime.UtcNow
                };

                var user = new ApplicationUser
                {
                    UserName = "status.history",
                    NormalizedUserName = "STATUS.HISTORY",
                    Email = "status.history@stockpilot.local",
                    NormalizedEmail = "STATUS.HISTORY@STOCKPILOT.LOCAL",
                    FullName = CurrentUserName,
                    IsActive = true,
                    CreatedDate = DateTime.UtcNow,
                    SecurityStamp = Guid.NewGuid().ToString("N"),
                    ConcurrencyStamp = Guid.NewGuid().ToString("N")
                };

                context.AddRange(category, brand, supplier, warehouse, shelf, product, customer, cargo, user);
                await context.SaveChangesAsync();

                context.Stocks.Add(new Stock
                {
                    ProductId = product.Id,
                    WarehouseId = warehouse.Id,
                    ShelfId = shelf.Id,
                    Quantity = 5,
                    CreatedDate = DateTime.UtcNow
                });

                var order = new Order
                {
                    OrderNumber = "SO-2026-900001",
                    CustomerId = customer.Id,
                    CargoCompanyId = cargo.Id,
                    OrderDate = DateTime.UtcNow,
                    Status = OrderStatus.New,
                    TotalAmount = 15,
                    Note = "Initial order",
                    CreatedDate = DateTime.UtcNow,
                    OrderItems =
                    [
                        new OrderItem
                        {
                            ProductId = product.Id,
                            Quantity = 1,
                            UnitPrice = 15,
                            LineTotal = 15,
                            CreatedDate = DateTime.UtcNow
                        }
                    ]
                };

                var returnReason = new ReturnReason
                {
                    Name = "Defective",
                    IsActive = true,
                    CreatedDate = DateTime.UtcNow
                };

                var returnHeader = new ReturnHeader
                {
                    ReturnNo = "RT-2026-900001",
                    Order = order,
                    ReturnReason = returnReason,
                    Status = ReturnStatus.Pending,
                    Description = "Initial return",
                    CreatedByUserId = user.Id,
                    CreatedDate = DateTime.UtcNow,
                    Items =
                    [
                        new ReturnItem
                        {
                            OrderItem = order.OrderItems.First(),
                            ProductId = product.Id,
                            Quantity = 1,
                            ProductCondition = ProductCondition.New,
                            CreatedDate = DateTime.UtcNow
                        }
                    ]
                };

                var purchaseOrder = new PurchaseOrder
                {
                    PurchaseOrderNumber = "PO-2026-900001",
                    SupplierId = supplier.Id,
                    WarehouseId = warehouse.Id,
                    Status = PurchaseOrderStatus.Draft,
                    OrderDate = DateTime.UtcNow,
                    TotalAmount = 10,
                    CreatedDate = DateTime.UtcNow,
                    Items =
                    [
                        new PurchaseOrderItem
                        {
                            ProductId = product.Id,
                            Quantity = 1,
                            UnitPrice = 10,
                            LineTotal = 10,
                            CreatedDate = DateTime.UtcNow
                        }
                    ]
                };

                context.AddRange(order, returnReason, returnHeader, purchaseOrder);
                await context.SaveChangesAsync();

                OrderId = order.Id;
                ReturnHeaderId = returnHeader.Id;
                PurchaseOrderId = purchaseOrder.Id;
                SupplierId = supplier.Id;
                WarehouseId = warehouse.Id;
                ProductId = product.Id;
            }
        }

        public async ValueTask DisposeAsync()
        {
            await using var masterConnection = new SqlConnection("Server=localhost\\SQLEXPRESS;Database=master;Trusted_Connection=True;TrustServerCertificate=True;");
            await masterConnection.OpenAsync();
            await using var command = masterConnection.CreateCommand();
            command.CommandText = $@"
IF DB_ID('{_databaseName}') IS NOT NULL
BEGIN
    ALTER DATABASE [{_databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
    DROP DATABASE [{_databaseName}];
END";
            await command.ExecuteNonQueryAsync();
        }
    }

    private sealed class FixedCurrentUserService : ICurrentUserService
    {
        private readonly string _userName;

        public FixedCurrentUserService(string userName)
        {
            _userName = userName;
        }

        public Task<CurrentUserContextDto> GetCurrentUserAsync(CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new CurrentUserContextDto
            {
                UserId = 1,
                UserName = _userName,
                RoleName = "Manager",
                CorrelationId = "test-correlation"
            });
        }
    }

    private sealed class FakeStockMovementService : IStockMovementService
    {
        private readonly bool _failReceipt;

        public FakeStockMovementService(bool failReceipt = false)
        {
            _failReceipt = failReceipt;
        }

        public Task<PagedResult<StockMovementListDto>> GetPagedAsync(StockMovementFilterDto filter) => throw new NotSupportedException();
        public Task<OperationResult> CreateAsync(CreateStockMovementDto dto) => throw new NotSupportedException();
        public Task<OperationResult> ApplyAdjustmentAsync(CreateStockMovementDto dto) => throw new NotSupportedException();
        public Task<OperationResult> CreateOrderShipmentAsync(string orderNo, int productId, int quantity, DateTime movementDate) => Task.FromResult(OperationResult.Success("OK"));
        public Task<OperationResult> CreatePurchaseReceiptAsync(int productId, int warehouseId, decimal quantity, string purchaseOrderNumber, DateTime movementDate)
            => Task.FromResult(_failReceipt ? OperationResult.Failure("Stok hareketi kaydedilemedi.", "Zorunlu test hatasi.") : OperationResult.Success("OK"));
        public Task<OperationResult> CreatePurchaseReceiptSafeAsync(int productId, int warehouseId, decimal quantity, string purchaseOrderNumber, DateTime movementDate)
            => CreatePurchaseReceiptAsync(productId, warehouseId, quantity, purchaseOrderNumber, movementDate);
        public Task<OperationResult> CreateReturnReceiptAsync(int productId, int warehouseId, decimal quantity, string returnNo, DateTime movementDate) => Task.FromResult(OperationResult.Success("OK"));
        public Task<StockMovementDetailDto?> GetDetailAsync(int id) => throw new NotSupportedException();
    }

    private sealed class FakeNotificationService : INotificationService
    {
        public Task<NotificationStatsDto> GetStatsAsync(int userId, string roleName, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<NotificationWidgetDto> GetWidgetAsync(int userId, string roleName, int take = 10, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<PagedResult<NotificationListDto>> GetPagedAsync(NotificationFilterDto filter, int userId, string roleName, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<NotificationDetailDto?> GetDetailAsync(int id, int userId, string roleName, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<OperationResult> CreateAsync(CreateNotificationDto dto, CancellationToken cancellationToken = default) => Task.FromResult(OperationResult.Success("OK"));
        public Task<OperationResult> MarkAsReadAsync(int id, int userId, string roleName, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<OperationResult> MarkAllAsReadAsync(int userId, string roleName, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<OperationResult> ArchiveAsync(int id, int userId, string roleName, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<byte[]> ExportExcelAsync(NotificationFilterDto filter, int userId, string roleName, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<byte[]> ExportCsvAsync(NotificationFilterDto filter, int userId, string roleName, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
