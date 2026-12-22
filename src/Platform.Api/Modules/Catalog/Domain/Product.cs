using Platform.BuildingBlocks.TenantContext;

namespace Platform.Modules.Catalog.Domain;

public enum ProductStatus : byte { Draft = 0, Active = 1, Archived = 2 }

public sealed class Product : ITenantOwned
{
    public Guid ProductId { get; set; }
    public Guid TenantId { get; set; }
    public Guid? CategoryId { get; set; }
    public Category? Category { get; set; }
    public required string Name { get; set; }
    public required string Slug { get; set; }
    public string? Description { get; set; }
    /// <summary>Which silhouette the try-on uses: top, dress, pants or skirt. Empty means try-on is off for this product.</summary>
    public string? GarmentType { get; set; }
    public ProductStatus Status { get; set; }
    public DateTime? PublishedAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public List<ProductVariant> Variants { get; set; } = [];
    public List<ProductImage> Images { get; set; } = [];
}
