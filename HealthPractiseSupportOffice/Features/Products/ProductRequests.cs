using System.ComponentModel.DataAnnotations;

namespace HealthPractiseSupportOffice.Features.Products;

/// <summary>Fields used to create or replace a product.</summary>
public sealed class ProductRequest
{
    /// <summary>Unique stock-keeping unit.</summary>
    /// <example>SKU-1001</example>
    [Required, StringLength(64, MinimumLength = 1)]
    [RegularExpression("^[A-Za-z0-9][A-Za-z0-9._-]*$")]
    public string Sku { get; set; } = string.Empty;

    /// <summary>Display name of the product.</summary>
    /// <example>Example product</example>
    [Required, StringLength(200, MinimumLength = 1)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Optional product description.</summary>
    /// <example>A starter product</example>
    [StringLength(2000)]
    public string? Description { get; set; }

    /// <summary>Unit price, greater than zero.</summary>
    /// <example>19.95</example>
    [Range(typeof(decimal), "0.01", "9999999999999999.99")]
    public decimal Price { get; set; }
}

public sealed record ProductResponse(
    Guid Id,
    string Sku,
    string Name,
    string? Description,
    decimal Price,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);

public sealed record ProductPageResponse(
    IReadOnlyList<ProductResponse> Items,
    int Page,
    int PageSize,
    int TotalCount);
