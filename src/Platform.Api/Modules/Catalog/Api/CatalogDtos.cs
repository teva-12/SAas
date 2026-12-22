using System.Text.RegularExpressions;

namespace Platform.Modules.Catalog.Api;

public sealed record VariantInput(string? Sku, string? Size, string? Color, long PriceMinor, long? CompareAtPriceMinor);
public sealed record CreateProductRequest(string? Name, string? Slug, string? Description, Guid? CategoryId, List<VariantInput>? Variants, string? GarmentType = null);
public sealed record UpdateProductRequest(string? Name, string? Description, Guid? CategoryId, string? GarmentType = null);
public sealed record UpdateVariantRequest(string? Size, string? Color, long PriceMinor, long? CompareAtPriceMinor, bool IsActive);
public sealed record CreateCategoryRequest(string? Name, string? Slug, Guid? ParentId, int SortOrder);
public sealed record AddImageRequest(string? Url, string? AltText, int SortOrder);

public static partial class CatalogRules
{
    public const long MaxPriceMinor = 10_000_000_000; // 100 million major units: a sanity cap, not a business rule

    [GeneratedRegex("^[a-z0-9]+(?:-[a-z0-9]+)*$")] private static partial Regex SlugRegex();
    [GeneratedRegex("^[A-Za-z0-9][A-Za-z0-9._-]{0,63}$")] private static partial Regex SkuRegex();

    public static void Required(Dictionary<string, string[]> e, string key, string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Trim().Length > max) e[key] = [$"Required, at most {max} characters."];
    }

    public static void Slug(Dictionary<string, string[]> e, string key, string slug, int max = 220)
    {
        if (slug.Length is < 1 || slug.Length > max || !SlugRegex().IsMatch(slug))
            e[key] = ["Use lowercase letters, digits and single hyphens."];
    }

    public static void Variant(Dictionary<string, string[]> e, string prefix, string? sku, string? size, string? color,
        long price, long? compareAt, bool requireSku)
    {
        string K(string n) => prefix.Length == 0 ? n : prefix + "." + n;
        if (requireSku && (sku is null || !SkuRegex().IsMatch(sku.Trim()))) e[K("sku")] = ["SKU: letters, digits, . _ - (max 64)."];
        if (size is { Length: > 32 }) e[K("size")] = ["At most 32 characters."];
        if (color is { Length: > 32 }) e[K("color")] = ["At most 32 characters."];
        if (price < 1 || price > MaxPriceMinor) e[K("priceMinor")] = ["Price must be a positive integer in minor units (e.g. piastres)."];
        if (compareAt is { } c && (c <= price || c > MaxPriceMinor)) e[K("compareAtPriceMinor")] = ["Must be greater than the price."];
    }

    public static readonly HashSet<string> GarmentTypes = ["top", "dress", "pants", "skirt"];

    public static void GarmentType(Dictionary<string, string[]> e, string? value)
    {
        if (value is not null && !GarmentTypes.Contains(value)) e["garmentType"] = ["One of: top, dress, pants, skirt."];
    }

    public static bool IsHttpsUrl(string? s) =>
        s is { Length: > 0 and <= 2048 } && Uri.TryCreate(s, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps;
}
