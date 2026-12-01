using Platform.BuildingBlocks.TenantContext;

namespace Platform.Modules.Catalog.Domain;

public sealed class Category : ITenantOwned
{
    public Guid CategoryId { get; set; }
    public Guid TenantId { get; set; }
    public Guid? ParentId { get; set; }
    public Category? Parent { get; set; }
    public required string Name { get; set; }
    public required string Slug { get; set; }
    public int SortOrder { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>A sellable unit (size/colour). Prices are integers in minor units (e.g. piastres) to avoid rounding errors.</summary>
public sealed class ProductVariant : ITenantOwned
{
    public Guid VariantId { get; set; }
    public Guid TenantId { get; set; }
    public Guid ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public required string Sku { get; set; }
    public string? Size { get; set; }
    public string? Color { get; set; }
    public long PriceMinor { get; set; }
    public long? CompareAtPriceMinor { get; set; }
    public required string CurrencyCode { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class ProductImage : ITenantOwned
{
    public Guid ImageId { get; set; }
    public Guid TenantId { get; set; }
    public Guid ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public required string Url { get; set; }
    public string? AltText { get; set; }
    public int SortOrder { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
