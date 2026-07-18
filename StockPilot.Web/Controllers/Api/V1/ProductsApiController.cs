using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using StockPilot.Application.Products.Dtos;
using StockPilot.Application.Products.Services;
using StockPilot.Infrastructure.Persistence;
using StockPilot.Shared.Constants;

namespace StockPilot.Web.Controllers.Api.V1;

[Route("api/v1/products")]
[EnableRateLimiting("api")]
public class ProductsApiController : ApiV1ControllerBase
{
    private readonly IProductService _productService;
    private readonly AppDbContext _context;

    public ProductsApiController(IProductService productService, AppDbContext context)
    {
        _productService = productService;
        _context = context;
    }

    [HttpGet]
    [ProducesResponseType(typeof(StockPilot.Shared.Models.PagedResult<ProductListDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPaged([FromQuery] ProductFilterDto filter, CancellationToken cancellationToken)
    {
        _ = cancellationToken;
        return Ok(await _productService.GetPagedAsync(filter));
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(ProductDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
    {
        _ = cancellationToken;
        var product = await _productService.GetDetailAsync(id);
        return product is null ? NotFoundProblem() : Ok(product);
    }

    [HttpPost]
    [ProducesResponseType(typeof(ProductDetailDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [Authorize(Roles = $"{RoleConstants.Admin},{RoleConstants.Manager},{RoleConstants.Warehouse},{RoleConstants.Sales}")]
    public async Task<IActionResult> Create([FromBody] CreateProductDto dto, CancellationToken cancellationToken)
    {
        _ = cancellationToken;
        var result = await _productService.CreateAsync(dto);
        if (!result.Succeeded)
        {
            return MapOperationResult(result);
        }

        var created = await ResolveCreatedProductAsync(dto);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [Authorize(Roles = $"{RoleConstants.Admin},{RoleConstants.Manager},{RoleConstants.Warehouse},{RoleConstants.Sales}")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateProductDto dto, CancellationToken cancellationToken)
    {
        _ = cancellationToken;
        dto.Id = id;

        var result = await _productService.UpdateAsync(dto);
        return result.Succeeded ? NoContent() : MapOperationResult(result);
    }

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [Authorize(Roles = $"{RoleConstants.Admin},{RoleConstants.Manager},{RoleConstants.Warehouse},{RoleConstants.Sales}")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        _ = cancellationToken;
        var result = await _productService.SoftDeleteAsync(id);
        return result.Succeeded ? NoContent() : MapOperationResult(result);
    }

    private async Task<ProductDetailDto> ResolveCreatedProductAsync(CreateProductDto dto)
    {
        var created = await _context.Products
            .AsNoTracking()
            .Include(x => x.Category)
            .Include(x => x.Brand)
            .Include(x => x.Supplier)
            .Where(x => x.Name == dto.Name.Trim())
            .OrderByDescending(x => x.CreatedDate)
            .ThenByDescending(x => x.Id)
            .Select(x => new ProductDetailDto
            {
                Id = x.Id,
                RowVersion = x.RowVersion,
                SKU = x.SKU,
                Barcode = x.Barcode,
                Name = x.Name,
                Description = x.Description,
                CategoryName = x.Category.Name,
                BrandName = x.Brand.Name,
                SupplierName = x.Supplier.CompanyName,
                PurchasePrice = x.PurchasePrice,
                SalePrice = x.SalePrice,
                VatRate = x.VatRate,
                CriticalStockLevel = x.CriticalStockLevel,
                IsActive = x.IsActive,
                CreatedDate = x.CreatedDate,
                UpdatedDate = x.UpdatedDate,
                ProfitAmount = x.SalePrice - x.PurchasePrice,
                ProfitRate = x.PurchasePrice == 0 ? 0 : ((x.SalePrice - x.PurchasePrice) / x.PurchasePrice) * 100,
                PriceWithVat = x.SalePrice * (1 + (x.VatRate / 100))
            })
            .FirstAsync();

        return created;
    }
}
