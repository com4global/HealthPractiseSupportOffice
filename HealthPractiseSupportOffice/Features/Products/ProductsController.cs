using System.ComponentModel.DataAnnotations;
using HealthPractiseSupportOffice.Domain.Products;
using HealthPractiseSupportOffice.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace HealthPractiseSupportOffice.Features.Products;

[ApiController]
[Route("api/v1/products")]
[Produces("application/json")]
public sealed class ProductsController(ProductDbContext db) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = "products.read")]
    [ProducesResponseType<ProductPageResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ProductPageResponse>> GetProducts(
        [FromQuery, Range(1, 21_474_836)] int page = 1,
        [FromQuery, Range(1, 100)] int pageSize = 20,
        [FromQuery, StringLength(200)] string? search = null,
        CancellationToken cancellationToken = default)
    {
        var products = db.Products.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            products = products.Where(product => product.Name.Contains(term) || product.Sku.Contains(term));
        }

        var totalCount = await products.CountAsync(cancellationToken);
        var items = await products.OrderBy(product => product.Name).ThenBy(product => product.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(product => ToResponse(product))
            .ToListAsync(cancellationToken);

        return Ok(new ProductPageResponse(items, page, pageSize, totalCount));
    }

    [HttpGet("{id:guid}")]
    [Authorize(Policy = "products.read")]
    [ProducesResponseType<ProductResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ProductResponse>> GetProduct(Guid id, CancellationToken cancellationToken)
    {
        var product = await db.Products.AsNoTracking().SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        return product is null ? NotFoundProblem() : Ok(ToResponse(product));
    }

    [HttpPost]
    [Authorize(Policy = "products.write")]
    [ProducesResponseType<ProductResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ProductResponse>> CreateProduct(ProductRequest request, CancellationToken cancellationToken)
    {
        var sku = request.Sku.Trim();
        if (await db.Products.AnyAsync(item => item.Sku == sku, cancellationToken))
            return ConflictProblem("A product with this SKU already exists.");

        var now = DateTimeOffset.UtcNow;
        var product = new Product
        {
            Id = Guid.NewGuid(),
            Sku = sku,
            Name = request.Name.Trim(),
            Description = NormalizeDescription(request.Description),
            Price = request.Price,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        db.Products.Add(product);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsSkuUniqueViolation(exception))
        {
            return ConflictProblem("A product with this SKU already exists.");
        }

        return CreatedAtAction(nameof(GetProduct), new { id = product.Id }, ToResponse(product));
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = "products.write")]
    [ProducesResponseType<ProductResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ProductResponse>> UpdateProduct(Guid id, ProductRequest request, CancellationToken cancellationToken)
    {
        var product = await db.Products.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (product is null)
            return NotFoundProblem();

        var sku = request.Sku.Trim();
        if (await db.Products.AnyAsync(item => item.Id != id && item.Sku == sku, cancellationToken))
            return ConflictProblem("A product with this SKU already exists.");

        product.Sku = sku;
        product.Name = request.Name.Trim();
        product.Description = NormalizeDescription(request.Description);
        product.Price = request.Price;
        product.UpdatedAtUtc = DateTimeOffset.UtcNow;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsSkuUniqueViolation(exception))
        {
            return ConflictProblem("A product with this SKU already exists.");
        }

        return Ok(ToResponse(product));
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = "products.write")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> DeleteProduct(Guid id, CancellationToken cancellationToken)
    {
        var product = await db.Products.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (product is null)
            return NotFoundProblem();

        db.Products.Remove(product);
        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    private ObjectResult NotFoundProblem()
    {
        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status404NotFound,
            Title = "Product not found.",
            Type = "https://tools.ietf.org/html/rfc9110#section-15.5.5"
        };
        problem.Extensions["traceId"] = HttpContext.TraceIdentifier;
        return NotFound(problem);
    }

    private ObjectResult ConflictProblem(string detail)
    {
        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status409Conflict,
            Title = "Conflict.",
            Detail = detail,
            Type = "https://tools.ietf.org/html/rfc9110#section-15.5.10"
        };
        problem.Extensions["traceId"] = HttpContext.TraceIdentifier;
        return Conflict(problem);
    }

    private static ProductResponse ToResponse(Product product) => new(
        product.Id, product.Sku, product.Name, product.Description, product.Price,
        product.CreatedAtUtc, product.UpdatedAtUtc);

    private static string? NormalizeDescription(string? description) =>
        string.IsNullOrWhiteSpace(description) ? null : description.Trim();

    private static bool IsSkuUniqueViolation(DbUpdateException exception) =>
        exception.GetBaseException() is SqlException { Number: 2601 or 2627 };
}
