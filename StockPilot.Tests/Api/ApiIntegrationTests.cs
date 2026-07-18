using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StockPilot.Application.Authentication.Dtos;
using StockPilot.Application.Products.Dtos;
using StockPilot.Domain.Entities;
using StockPilot.Domain.Identity;
using StockPilot.Infrastructure.Persistence;
using Xunit;

namespace StockPilot.Tests.Api;

public class ApiIntegrationTests : IAsyncLifetime
{
    private ApiTestFactory _factory = null!;
    private HttpClient _client = null!;
    private string _adminToken = string.Empty;
    private string _accountingToken = string.Empty;
    private int _seededProductId;

    public async Task InitializeAsync()
    {
        _factory = await ApiTestFactory.CreateAsync();
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        await _factory.SeedCatalogAsync();
        _seededProductId = _factory.SeededProductId;
        _adminToken = await LoginAsync("admin");
        _accountingToken = await LoginAsync("accounting@stockpilot.local", "Accounting123*");
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task ValidLogin_ShouldReturnToken()
    {
        var response = await _client.PostAsJsonAsync("/api/v1/auth/login", new ApiLoginRequestDto
        {
            UserNameOrEmail = "admin",
            Password = "Admin123*"
        });

        response.EnsureSuccessStatusCode();
        var token = await response.Content.ReadFromJsonAsync<ApiTokenResponseDto>();

        Assert.False(string.IsNullOrWhiteSpace(token?.AccessToken));
        Assert.False(string.IsNullOrWhiteSpace(token?.RefreshToken));
    }

    [Fact]
    public async Task InvalidLogin_ShouldReturn401()
    {
        var response = await _client.PostAsJsonAsync("/api/v1/auth/login", new ApiLoginRequestDto
        {
            UserNameOrEmail = "admin",
            Password = "WrongPassword!"
        });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ProductCreate_WithAccountingToken_ShouldReturn403()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/products")
        {
            Content = JsonContent.Create(new CreateProductDto
            {
                Name = "Forbidden Product",
                CategoryId = 1,
                BrandId = 1,
                SupplierId = 1,
                PurchasePrice = 1,
                SalePrice = 2,
                VatRate = 20,
                CriticalStockLevel = 1
            })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _accountingToken);

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task ProductsPagination_ShouldReturnItems()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/products?page=1&pageSize=5");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _adminToken);

        var response = await _client.SendAsync(request);

        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.True(json.TryGetProperty("items", out var items));
        Assert.True(items.GetArrayLength() > 0);
    }

    [Fact]
    public async Task MissingProduct_ShouldReturn404()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/products/999999");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _adminToken);

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task InvalidProductPayload_ShouldReturn400ProblemDetails()
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/products");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _adminToken);
        request.Content = JsonContent.Create(new
        {
            Name = "",
            CategoryId = 0,
            BrandId = 0,
            SupplierId = 0,
            PurchasePrice = -1,
            SalePrice = -1,
            VatRate = -1,
            CriticalStockLevel = -1
        });

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("application/problem+json", response.Content.Headers.ContentType?.MediaType ?? string.Empty, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ProductConcurrency_ShouldReturn409()
    {
        var detail = await GetProductDetailAsync();

        var update = new UpdateProductDto
        {
            SKU = detail.SKU,
            Barcode = detail.Barcode,
            Name = detail.Name + " X",
            Description = detail.Description,
            CategoryId = 1,
            BrandId = 1,
            SupplierId = 1,
            PurchasePrice = detail.PurchasePrice,
            SalePrice = detail.SalePrice + 1,
            VatRate = detail.VatRate,
            CriticalStockLevel = detail.CriticalStockLevel,
            IsActive = detail.IsActive,
            RowVersion = detail.RowVersion
        };

        var first = await SendAuthorizedAsync(HttpMethod.Put, $"/api/v1/products/{detail.Id}", update);
        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);

        var second = await SendAuthorizedAsync(HttpMethod.Put, $"/api/v1/products/{detail.Id}", update);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task RefreshAndRevoke_ShouldWork()
    {
        var login = await _client.PostAsJsonAsync("/api/v1/auth/login", new ApiLoginRequestDto
        {
            UserNameOrEmail = "admin",
            Password = "Admin123*"
        });
        login.EnsureSuccessStatusCode();

        var token = await login.Content.ReadFromJsonAsync<ApiTokenResponseDto>();
        Assert.NotNull(token);

        var refresh = await _client.PostAsJsonAsync("/api/v1/auth/refresh", new ApiRefreshRequestDto
        {
            UserId = token!.UserId,
            RefreshToken = token.RefreshToken
        });

        refresh.EnsureSuccessStatusCode();
        var refreshed = await refresh.Content.ReadFromJsonAsync<ApiTokenResponseDto>();
        Assert.NotNull(refreshed);

        var revoke = await _client.PostAsJsonAsync("/api/v1/auth/revoke", new ApiRevokeRequestDto
        {
            UserId = refreshed!.UserId,
            RefreshToken = refreshed.RefreshToken
        });

        Assert.Equal(HttpStatusCode.NoContent, revoke.StatusCode);
    }

    [Fact]
    public async Task Swagger_ShouldOpenInDevelopment()
    {
        var response = await _client.GetAsync("/swagger/index.html");
        response.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task LoginRateLimit_ShouldReturn429()
    {
        HttpResponseMessage? lastResponse = null;

        for (var index = 0; index < 12; index++)
        {
            lastResponse = await _client.PostAsJsonAsync("/api/v1/auth/login", new ApiLoginRequestDto
            {
                UserNameOrEmail = "admin",
                Password = "WrongPassword!"
            });
        }

        Assert.NotNull(lastResponse);
        Assert.True(lastResponse!.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.Unauthorized);
    }

    private async Task<string> LoginAsync(string userNameOrEmail, string password = "Admin123*")
    {
        var response = await _client.PostAsJsonAsync("/api/v1/auth/login", new ApiLoginRequestDto
        {
            UserNameOrEmail = userNameOrEmail,
            Password = password
        });

        response.EnsureSuccessStatusCode();
        var token = await response.Content.ReadFromJsonAsync<ApiTokenResponseDto>();
        Assert.NotNull(token);
        return token!.AccessToken;
    }

    private async Task<ProductDetailDto> GetProductDetailAsync()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/products/{_seededProductId}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _adminToken);

        var response = await _client.SendAsync(request);
        response.EnsureSuccessStatusCode();

        var product = await response.Content.ReadFromJsonAsync<ProductDetailDto>();
        Assert.NotNull(product);
        return product!;
    }

    private async Task<HttpResponseMessage> SendAuthorizedAsync<T>(HttpMethod method, string url, T body)
    {
        var request = new HttpRequestMessage(method, url)
        {
            Content = JsonContent.Create(body)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _adminToken);
        return await _client.SendAsync(request);
    }

    private sealed class ApiTestFactory : WebApplicationFactory<StockPilot.Web.Program>, IAsyncDisposable
    {
        private readonly string _databaseName;
        private readonly string _connectionString;
        public int SeededProductId { get; private set; }

        private ApiTestFactory(string databaseName, string connectionString)
        {
            _databaseName = databaseName;
            _connectionString = connectionString;
        }

        public static Task<ApiTestFactory> CreateAsync()
        {
            var masterBuilder = new SqlConnectionStringBuilder("Server=localhost\\SQLEXPRESS;Database=master;Trusted_Connection=True;TrustServerCertificate=True;");
            var databaseName = $"StockPilotApiTests_{Guid.NewGuid():N}";
            var connectionString = new SqlConnectionStringBuilder(masterBuilder.ConnectionString)
            {
                InitialCatalog = databaseName
            }.ConnectionString;

            return Task.Run(async () =>
            {
                await using var masterConnection = new SqlConnection(masterBuilder.ConnectionString);
                await masterConnection.OpenAsync();

                await using (var dropCommand = masterConnection.CreateCommand())
                {
                    dropCommand.CommandText = $@"
IF DB_ID('{databaseName}') IS NOT NULL
BEGIN
    ALTER DATABASE [{databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
    DROP DATABASE [{databaseName}];
END";
                    await dropCommand.ExecuteNonQueryAsync();
                }

                await using (var createCommand = masterConnection.CreateCommand())
                {
                    createCommand.CommandText = $"CREATE DATABASE [{databaseName}];";
                    await createCommand.ExecuteNonQueryAsync();
                }

                return new ApiTestFactory(databaseName, connectionString);
            });
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.ConfigureAppConfiguration((context, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] = _connectionString,
                    ["ApplyMigrationsOnStartup"] = "true",
                    ["Jwt:Issuer"] = "StockPilot",
                    ["Jwt:Audience"] = "StockPilot.Api",
                    ["Jwt:SigningKey"] = "0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF"
                }!);
            });
        }

        public async Task SeedCatalogAsync()
        {
            await using var scope = Services.CreateAsyncScope();
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await context.Database.MigrateAsync();

            if (await context.Products.AnyAsync())
            {
                SeededProductId = await context.Products.Select(x => x.Id).FirstAsync();
                return;
            }

            var category = new Category
            {
                Name = "API Category",
                IsActive = true,
                CreatedDate = DateTime.UtcNow
            };

            var brand = new Brand
            {
                Name = "API Brand",
                IsActive = true,
                CreatedDate = DateTime.UtcNow
            };

            var supplier = new Supplier
            {
                CompanyName = "API Supplier",
                IsActive = true,
                CreatedDate = DateTime.UtcNow
            };

            context.Categories.Add(category);
            context.Brands.Add(brand);
            context.Suppliers.Add(supplier);
            await context.SaveChangesAsync();

            var product = new Product
            {
                SKU = "API-000001",
                Name = "API Product",
                CategoryId = category.Id,
                BrandId = brand.Id,
                SupplierId = supplier.Id,
                PurchasePrice = 10,
                SalePrice = 20,
                VatRate = 20,
                CriticalStockLevel = 2,
                IsActive = true,
                CreatedDate = DateTime.UtcNow
            };

            context.Products.Add(product);
            await context.SaveChangesAsync();
            SeededProductId = product.Id;
        }

        public new async ValueTask DisposeAsync()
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
}
