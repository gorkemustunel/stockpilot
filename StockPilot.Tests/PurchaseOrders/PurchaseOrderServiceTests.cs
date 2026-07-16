using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StockPilot.Application.PurchaseOrders.Dtos;
using StockPilot.Application.PurchaseOrders.Services;
using StockPilot.Application.StockMovements.Dtos;
using StockPilot.Application.StockMovements.Services;
using StockPilot.Domain.Entities;
using StockPilot.Domain.Enums;
using StockPilot.Infrastructure.Persistence;
using StockPilot.Infrastructure.Services.Audits;
using StockPilot.Infrastructure.Services.PurchaseOrders;
using StockPilot.Infrastructure.Services.StockMovements;
using StockPilot.Infrastructure.Services.Workflows;
using StockPilot.Shared.Models;
using Xunit;

namespace StockPilot.Tests.PurchaseOrders;

public class PurchaseOrderServiceTests
{
    [Fact]
    public async Task DraftToApproved_ShouldSucceed()
    {
        await using var harness = await PurchaseOrderTestHarness.CreateAsync();
        var purchaseOrder = await harness.CreatePurchaseOrderAsync();

        var result = await harness.CreateService().ChangeStatusAsync(new ChangePurchaseOrderStatusDto
        {
            PurchaseOrderId = purchaseOrder.Id,
            NewStatus = PurchaseOrderStatus.Approved.ToString()
        });

        Assert.True(result.Succeeded);

        await using var verifyContext = harness.CreateDbContext();
        var storedStatus = await verifyContext.PurchaseOrders
            .Where(x => x.Id == purchaseOrder.Id)
            .Select(x => x.Status)
            .SingleAsync();

        Assert.Equal(PurchaseOrderStatus.Approved, storedStatus);
    }

    [Fact]
    public async Task DraftToReceived_ShouldFail()
    {
        await using var harness = await PurchaseOrderTestHarness.CreateAsync();
        var purchaseOrder = await harness.CreatePurchaseOrderAsync();

        var result = await harness.CreateService().ChangeStatusAsync(new ChangePurchaseOrderStatusDto
        {
            PurchaseOrderId = purchaseOrder.Id,
            NewStatus = PurchaseOrderStatus.Received.ToString()
        });

        Assert.False(result.Succeeded);
        Assert.Contains("izin verilmiyor", result.Message + string.Join(" ", result.Errors));
    }

    [Fact]
    public async Task ApprovedToOrdered_ShouldSucceed()
    {
        await using var harness = await PurchaseOrderTestHarness.CreateAsync();
        var purchaseOrder = await harness.CreatePurchaseOrderAsync();
        await harness.MoveToStatusAsync(purchaseOrder.Id, PurchaseOrderStatus.Approved);

        var result = await harness.CreateService().ChangeStatusAsync(new ChangePurchaseOrderStatusDto
        {
            PurchaseOrderId = purchaseOrder.Id,
            NewStatus = PurchaseOrderStatus.Ordered.ToString()
        });

        Assert.True(result.Succeeded);
    }

    [Fact]
    public async Task OrderedToReceived_ShouldIncreaseStockAndCreateMovements()
    {
        await using var harness = await PurchaseOrderTestHarness.CreateAsync(useRealStockMovementService: true);
        var purchaseOrder = await harness.CreatePurchaseOrderAsync();
        await harness.MoveToStatusAsync(purchaseOrder.Id, PurchaseOrderStatus.Approved);
        await harness.MoveToStatusAsync(purchaseOrder.Id, PurchaseOrderStatus.Ordered);

        var result = await harness.CreateService(useRealStockMovementService: true).ChangeStatusAsync(new ChangePurchaseOrderStatusDto
        {
            PurchaseOrderId = purchaseOrder.Id,
            NewStatus = PurchaseOrderStatus.Received.ToString()
        });

        Assert.True(result.Succeeded);

        await using var verifyContext = harness.CreateDbContext();
        var stockQuantities = await verifyContext.Stocks
            .OrderBy(x => x.ProductId)
            .Select(x => x.Quantity)
            .ToListAsync();
        var movementCount = await verifyContext.StockMovements.CountAsync(x =>
            x.ReferenceNo == purchaseOrder.PurchaseOrderNumber &&
            x.MovementType == StockMovementType.In);

        Assert.Equal(new[] { 5, 3 }, stockQuantities);
        Assert.Equal(2, movementCount);
    }

    [Fact]
    public async Task ReceivedToCompleted_ShouldSucceed()
    {
        await using var harness = await PurchaseOrderTestHarness.CreateAsync(useRealStockMovementService: true);
        var purchaseOrder = await harness.CreatePurchaseOrderAsync();
        await harness.MoveToStatusAsync(purchaseOrder.Id, PurchaseOrderStatus.Approved);
        await harness.MoveToStatusAsync(purchaseOrder.Id, PurchaseOrderStatus.Ordered);
        await harness.MoveToStatusAsync(purchaseOrder.Id, PurchaseOrderStatus.Received, useRealStockMovementService: true);

        var result = await harness.CreateService(useRealStockMovementService: true).ChangeStatusAsync(new ChangePurchaseOrderStatusDto
        {
            PurchaseOrderId = purchaseOrder.Id,
            NewStatus = PurchaseOrderStatus.Completed.ToString()
        });

        Assert.True(result.Succeeded);
    }

    [Fact]
    public async Task CompletedToAnyOtherStatus_ShouldFail()
    {
        await using var harness = await PurchaseOrderTestHarness.CreateAsync(useRealStockMovementService: true);
        var purchaseOrder = await harness.CreatePurchaseOrderAsync();
        await harness.MoveToStatusAsync(purchaseOrder.Id, PurchaseOrderStatus.Approved);
        await harness.MoveToStatusAsync(purchaseOrder.Id, PurchaseOrderStatus.Ordered);
        await harness.MoveToStatusAsync(purchaseOrder.Id, PurchaseOrderStatus.Received, useRealStockMovementService: true);
        await harness.MoveToStatusAsync(purchaseOrder.Id, PurchaseOrderStatus.Completed, useRealStockMovementService: true);

        var result = await harness.CreateService(useRealStockMovementService: true).ChangeStatusAsync(new ChangePurchaseOrderStatusDto
        {
            PurchaseOrderId = purchaseOrder.Id,
            NewStatus = PurchaseOrderStatus.Cancelled.ToString()
        });

        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task CancelledToAnyOtherStatus_ShouldFail()
    {
        await using var harness = await PurchaseOrderTestHarness.CreateAsync();
        var purchaseOrder = await harness.CreatePurchaseOrderAsync();
        await harness.MoveToStatusAsync(purchaseOrder.Id, PurchaseOrderStatus.Cancelled);

        var result = await harness.CreateService().ChangeStatusAsync(new ChangePurchaseOrderStatusDto
        {
            PurchaseOrderId = purchaseOrder.Id,
            NewStatus = PurchaseOrderStatus.Approved.ToString()
        });

        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task ReceivedSecondTime_ShouldFailWithoutDuplicateMovement()
    {
        await using var harness = await PurchaseOrderTestHarness.CreateAsync(useRealStockMovementService: true);
        var purchaseOrder = await harness.CreatePurchaseOrderAsync();
        await harness.MoveToStatusAsync(purchaseOrder.Id, PurchaseOrderStatus.Approved);
        await harness.MoveToStatusAsync(purchaseOrder.Id, PurchaseOrderStatus.Ordered);
        await harness.MoveToStatusAsync(purchaseOrder.Id, PurchaseOrderStatus.Received, useRealStockMovementService: true);

        var firstMovementCount = await harness.CountReceiptMovementsAsync(purchaseOrder.PurchaseOrderNumber);
        var result = await harness.CreateService(useRealStockMovementService: true).ChangeStatusAsync(new ChangePurchaseOrderStatusDto
        {
            PurchaseOrderId = purchaseOrder.Id,
            NewStatus = PurchaseOrderStatus.Received.ToString()
        });
        var secondMovementCount = await harness.CountReceiptMovementsAsync(purchaseOrder.PurchaseOrderNumber);

        Assert.False(result.Succeeded);
        Assert.Equal(firstMovementCount, secondMovementCount);
    }

    [Fact]
    public async Task DuplicateProductLine_ShouldBeRejected()
    {
        await using var harness = await PurchaseOrderTestHarness.CreateAsync();

        var result = await harness.CreateService().CreateAsync(new CreatePurchaseOrderDto
        {
            SupplierId = harness.SupplierId,
            WarehouseId = harness.WarehouseId,
            OrderDate = DateTime.Today,
            Items =
            [
                new CreatePurchaseOrderItemDto { ProductId = harness.ProductIds[0], Quantity = 1, UnitPrice = 100 },
                new CreatePurchaseOrderItemDto { ProductId = harness.ProductIds[0], Quantity = 2, UnitPrice = 200 }
            ]
        });

        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task QuantityLessThanOrEqualZero_ShouldBeRejected()
    {
        await using var harness = await PurchaseOrderTestHarness.CreateAsync();

        var result = await harness.CreateService().CreateAsync(new CreatePurchaseOrderDto
        {
            SupplierId = harness.SupplierId,
            WarehouseId = harness.WarehouseId,
            OrderDate = DateTime.Today,
            Items =
            [
                new CreatePurchaseOrderItemDto { ProductId = harness.ProductIds[0], Quantity = 0, UnitPrice = 100 }
            ]
        });

        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task PassiveSupplier_ShouldBeRejected()
    {
        await using var harness = await PurchaseOrderTestHarness.CreateAsync();
        await harness.SetSupplierActiveAsync(false);

        var result = await harness.CreateService().CreateAsync(harness.BuildValidCreateDto());

        Assert.False(result.Succeeded);
        Assert.Contains("tedarikci", result.Message + string.Join(" ", result.Errors), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task PassiveWarehouse_ShouldBeRejected()
    {
        await using var harness = await PurchaseOrderTestHarness.CreateAsync();
        await harness.SetWarehouseActiveAsync(false);

        var result = await harness.CreateService().CreateAsync(harness.BuildValidCreateDto());

        Assert.False(result.Succeeded);
        Assert.Contains("depo", result.Message + string.Join(" ", result.Errors), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ReceiptFailure_ShouldRollbackStatusAndMovements()
    {
        await using var harness = await PurchaseOrderTestHarness.CreateAsync();
        var purchaseOrder = await harness.CreatePurchaseOrderAsync();
        await harness.MoveToStatusAsync(purchaseOrder.Id, PurchaseOrderStatus.Approved);
        await harness.MoveToStatusAsync(purchaseOrder.Id, PurchaseOrderStatus.Ordered);

        var failingService = harness.CreateService(fakeMovementResultFactory: (productId, _, _, _, _) =>
            productId == harness.ProductIds[1]
                ? OperationResult.Failure("Stok hareketi kaydedilemedi.", "Zorunlu test hatasi.")
                : OperationResult.Success("OK"));

        var result = await failingService.ChangeStatusAsync(new ChangePurchaseOrderStatusDto
        {
            PurchaseOrderId = purchaseOrder.Id,
            NewStatus = PurchaseOrderStatus.Received.ToString()
        });

        Assert.False(result.Succeeded);

        await using var verifyContext = harness.CreateDbContext();
        var storedStatus = await verifyContext.PurchaseOrders.Where(x => x.Id == purchaseOrder.Id).Select(x => x.Status).SingleAsync();
        var movementCount = await verifyContext.StockMovements.CountAsync(x => x.ReferenceNo == purchaseOrder.PurchaseOrderNumber);

        Assert.Equal(PurchaseOrderStatus.Ordered, storedStatus);
        Assert.Equal(0, movementCount);
    }

    [Fact]
    public async Task ParallelCreate_ShouldGenerateUniquePurchaseOrderNumbers()
    {
        await using var harness = await PurchaseOrderTestHarness.CreateAsync();
        var tasks = Enumerable.Range(0, 10)
            .Select(index => Task.Run(async () =>
            {
                var service = harness.CreateService();
                var result = await service.CreateAsync(new CreatePurchaseOrderDto
                {
                    SupplierId = harness.SupplierId,
                    WarehouseId = harness.WarehouseId,
                    OrderDate = DateTime.Today,
                    Notes = $"Parallel {index}",
                    Items =
                    [
                        new CreatePurchaseOrderItemDto
                        {
                            ProductId = harness.ProductIds[index % harness.ProductIds.Length],
                            Quantity = 1 + index,
                            UnitPrice = 10 + index
                        }
                    ]
                });

                return result;
            }))
            .ToArray();

        var results = await Task.WhenAll(tasks);

        Assert.All(results, result => Assert.True(result.Succeeded, result.Message));

        await using var verifyContext = harness.CreateDbContext();
        var purchaseOrderNumbers = await verifyContext.PurchaseOrders
            .OrderBy(x => x.Id)
            .Select(x => x.PurchaseOrderNumber)
            .ToListAsync();

        Assert.Equal(10, purchaseOrderNumbers.Count);
        Assert.Equal(10, purchaseOrderNumbers.Distinct(StringComparer.Ordinal).Count());
    }

    private sealed class PurchaseOrderTestHarness : IAsyncDisposable
    {
        private readonly string _databaseName;
        private readonly string _connectionString;
        private readonly DefaultHttpContext _httpContext;

        private PurchaseOrderTestHarness(string databaseName, string connectionString)
        {
            _databaseName = databaseName;
            _connectionString = connectionString;
            _httpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, "1")
                ], "TestAuth"))
            };
        }

        public int SupplierId { get; private set; }
        public int WarehouseId { get; private set; }
        public int[] ProductIds { get; private set; } = [];

        public static async Task<PurchaseOrderTestHarness> CreateAsync(bool useRealStockMovementService = false)
        {
            var builder = new SqlConnectionStringBuilder("Server=localhost\\SQLEXPRESS;Database=master;Trusted_Connection=True;TrustServerCertificate=True;");
            var databaseName = $"StockPilotPurchaseTests_{Guid.NewGuid():N}";
            var connectionString = new SqlConnectionStringBuilder(builder.ConnectionString)
            {
                InitialCatalog = databaseName
            }.ConnectionString;

            var harness = new PurchaseOrderTestHarness(databaseName, connectionString);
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

        public IPurchaseOrderService CreateService(
            bool useRealStockMovementService = false,
            Func<int, int, decimal, string, DateTime, OperationResult>? fakeMovementResultFactory = null)
        {
            var context = CreateDbContext();
            var httpContextAccessor = new HttpContextAccessor { HttpContext = _httpContext };
            var auditService = new AuditService(context, httpContextAccessor);
            var workflowService = new WorkflowService(context, httpContextAccessor, auditService, new ServiceCollection().BuildServiceProvider());
            IStockMovementService stockMovementService = useRealStockMovementService
                ? new StockMovementService(context, auditService, workflowService)
                : new FakeStockMovementService(fakeMovementResultFactory);

            return new PurchaseOrderService(context, httpContextAccessor, stockMovementService, auditService, workflowService);
        }

        public CreatePurchaseOrderDto BuildValidCreateDto()
        {
            return new CreatePurchaseOrderDto
            {
                SupplierId = SupplierId,
                WarehouseId = WarehouseId,
                OrderDate = DateTime.Today,
                Notes = "Test satin alma siparisi",
                Items =
                [
                    new CreatePurchaseOrderItemDto { ProductId = ProductIds[0], Quantity = 5, UnitPrice = 100 },
                    new CreatePurchaseOrderItemDto { ProductId = ProductIds[1], Quantity = 3, UnitPrice = 50 }
                ]
            };
        }

        public async Task<(int Id, string PurchaseOrderNumber)> CreatePurchaseOrderAsync()
        {
            var service = CreateService();
            var result = await service.CreateAsync(BuildValidCreateDto());
            if (!result.Succeeded)
            {
                throw new InvalidOperationException(result.Message);
            }

            await using var context = CreateDbContext();
            var purchaseOrder = await context.PurchaseOrders
                .OrderByDescending(x => x.Id)
                .Select(x => new { x.Id, x.PurchaseOrderNumber })
                .FirstAsync();

            return (purchaseOrder.Id, purchaseOrder.PurchaseOrderNumber);
        }

        public async Task MoveToStatusAsync(int id, PurchaseOrderStatus status, bool useRealStockMovementService = false)
        {
            var service = CreateService(useRealStockMovementService);
            var result = await service.ChangeStatusAsync(new ChangePurchaseOrderStatusDto
            {
                PurchaseOrderId = id,
                NewStatus = status.ToString()
            });

            if (!result.Succeeded)
            {
                throw new InvalidOperationException(result.Message);
            }
        }

        public async Task<int> CountReceiptMovementsAsync(string purchaseOrderNumber)
        {
            await using var context = CreateDbContext();
            return await context.StockMovements.CountAsync(x =>
                x.ReferenceNo == purchaseOrderNumber &&
                x.MovementType == StockMovementType.In);
        }

        public async Task SetSupplierActiveAsync(bool isActive)
        {
            await using var context = CreateDbContext();
            var supplier = await context.Suppliers.SingleAsync(x => x.Id == SupplierId);
            supplier.IsActive = isActive;
            await context.SaveChangesAsync();
        }

        public async Task SetWarehouseActiveAsync(bool isActive)
        {
            await using var context = CreateDbContext();
            var warehouse = await context.Warehouses.SingleAsync(x => x.Id == WarehouseId);
            warehouse.IsActive = isActive;
            await context.SaveChangesAsync();
        }

        private async Task InitializeAsync()
        {
            await using (var context = CreateDbContext())
            {
                await context.Database.MigrateAsync();

                var category = new Category
                {
                    Name = "Test Category",
                    Description = "Test",
                    IsActive = true,
                    CreatedDate = DateTime.UtcNow
                };
                var brand = new Brand
                {
                    Name = "Test Brand",
                    Description = "Test",
                    IsActive = true,
                    CreatedDate = DateTime.UtcNow
                };
                var supplier = new Supplier
                {
                    CompanyName = "Test Supplier",
                    ContactName = "Contact",
                    Email = "supplier@test.local",
                    IsActive = true,
                    CreatedDate = DateTime.UtcNow
                };
                var warehouse = new Warehouse
                {
                    Name = "Test Warehouse",
                    Code = "TWH",
                    IsActive = true,
                    CreatedDate = DateTime.UtcNow
                };

                context.Categories.Add(category);
                context.Brands.Add(brand);
                context.Suppliers.Add(supplier);
                context.Warehouses.Add(warehouse);
                await context.SaveChangesAsync();

                var products = new[]
                {
                    new Product
                    {
                        SKU = "TST-000001",
                        Name = "Test Product 1",
                        CategoryId = category.Id,
                        BrandId = brand.Id,
                        SupplierId = supplier.Id,
                        PurchasePrice = 50,
                        SalePrice = 100,
                        VatRate = 20,
                        CriticalStockLevel = 2,
                        IsActive = true,
                        CreatedDate = DateTime.UtcNow
                    },
                    new Product
                    {
                        SKU = "TST-000002",
                        Name = "Test Product 2",
                        CategoryId = category.Id,
                        BrandId = brand.Id,
                        SupplierId = supplier.Id,
                        PurchasePrice = 30,
                        SalePrice = 70,
                        VatRate = 20,
                        CriticalStockLevel = 2,
                        IsActive = true,
                        CreatedDate = DateTime.UtcNow
                    }
                };

                context.Products.AddRange(products);
                await context.SaveChangesAsync();

                SupplierId = supplier.Id;
                WarehouseId = warehouse.Id;
                ProductIds = products.Select(x => x.Id).ToArray();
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

    private sealed class FakeStockMovementService : IStockMovementService
    {
        private readonly Func<int, int, decimal, string, DateTime, OperationResult>? _receiptResultFactory;

        public FakeStockMovementService(Func<int, int, decimal, string, DateTime, OperationResult>? receiptResultFactory)
        {
            _receiptResultFactory = receiptResultFactory;
        }

        public Task<PagedResult<StockMovementListDto>> GetPagedAsync(StockMovementFilterDto filter) => throw new NotSupportedException();
        public Task<OperationResult> CreateAsync(CreateStockMovementDto dto) => throw new NotSupportedException();
        public Task<OperationResult> ApplyAdjustmentAsync(CreateStockMovementDto dto) => throw new NotSupportedException();
        public Task<OperationResult> CreateOrderShipmentAsync(string orderNo, int productId, int quantity, DateTime movementDate) => throw new NotSupportedException();
        public Task<OperationResult> CreatePurchaseReceiptAsync(int productId, int warehouseId, decimal quantity, string purchaseOrderNumber, DateTime movementDate)
            => Task.FromResult(_receiptResultFactory?.Invoke(productId, warehouseId, quantity, purchaseOrderNumber, movementDate) ?? OperationResult.Success("OK"));
        public Task<OperationResult> CreatePurchaseReceiptSafeAsync(int productId, int warehouseId, decimal quantity, string purchaseOrderNumber, DateTime movementDate)
            => CreatePurchaseReceiptAsync(productId, warehouseId, quantity, purchaseOrderNumber, movementDate);
        public Task<OperationResult> CreateReturnReceiptAsync(int productId, int warehouseId, decimal quantity, string returnNo, DateTime movementDate) => throw new NotSupportedException();
        public Task<StockMovementDetailDto?> GetDetailAsync(int id) => throw new NotSupportedException();
    }
}
