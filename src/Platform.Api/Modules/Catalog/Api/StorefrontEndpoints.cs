using Microsoft.EntityFrameworkCore;
using Platform.BuildingBlocks.TenantContext;
using Platform.Infrastructure.Persistence;
using Platform.Modules.Catalog.Domain;

namespace Platform.Modules.Catalog.Api;

/// <summary>Public, anonymous endpoints. The tenant comes ONLY from the Host header (StorefrontTenantMiddleware).</summary>
public static class StorefrontEndpoints
{
    public static IEndpointRouteBuilder MapStorefrontEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/v1/storefront");

        g.MapGet("/whoami", (ITenantContext t) => Results.Ok(new { t.TenantId, t.Source }));

        // What the storefront needs to render itself: name, language, currency and shipping rules.
        g.MapGet("/store", async (ITenantContext t, PlatformDbContext db, CancellationToken ct) =>
        {
            var id = t.TenantId ?? throw new TenantNotResolvedException();
            var store = await db.Tenants.AsNoTracking().Where(x => x.TenantId == id)
                .Select(x => new { x.Name, x.Slug, x.Locale, x.CurrencyCode }).FirstAsync(ct);
            var s = await db.StoreSettings.AsNoTracking().FirstOrDefaultAsync(ct);
            return Results.Ok(new { store.Name, store.Slug, store.Locale, store.CurrencyCode, ShippingFeeMinor = s?.ShippingFeeMinor ?? 0, s?.FreeShippingOverMinor });
        });

        g.MapGet("/categories", async (PlatformDbContext db, CancellationToken ct) =>
            Results.Ok(await db.Categories.AsNoTracking().OrderBy(c => c.SortOrder).ThenBy(c => c.Name)
                .Select(c => new { c.CategoryId, c.ParentId, c.Name, c.Slug }).ToListAsync(ct)));

        g.MapGet("/products", async (string? category, string? q, string? cursor, int? limit, PlatformDbContext db, CancellationToken ct) =>
        {
            var take = Math.Clamp(limit ?? 24, 1, 60);
            // Only published products that have at least one sellable variant are ever visible to shoppers.
            var query = db.Products.AsNoTracking().Where(p => p.Status == ProductStatus.Active && p.Variants.Any(v => v.IsActive));
            if (!string.IsNullOrWhiteSpace(category))
            {
                var cs = category.Trim().ToLowerInvariant();
                query = query.Where(p => p.Category != null && p.Category.Slug == cs);
            }
            if (!string.IsNullOrWhiteSpace(q)) { var term = q.Trim(); query = query.Where(p => p.Name.Contains(term)); }
            if (cursor is not null)
            {
                if (!Cursor.TryDecode(cursor, out var at, out var afterId)) return Results.Problem(statusCode: 400, title: "Invalid cursor.");
                query = query.Where(p => p.CreatedAtUtc < at || (p.CreatedAtUtc == at && p.ProductId.CompareTo(afterId) < 0));
            }

            var rows = await query.OrderByDescending(p => p.CreatedAtUtc).ThenByDescending(p => p.ProductId)
                .Select(p => new
                {
                    p.ProductId, p.Name, p.Slug, p.GarmentType, p.CreatedAtUtc,
                    Image = p.Images.OrderBy(i => i.SortOrder).Select(i => i.Url).FirstOrDefault(),
                    Variants = p.Variants.Where(v => v.IsActive).Select(v => new { v.Size, v.Color, v.PriceMinor, v.CurrencyCode }).ToList()
                })
                .Take(take + 1).ToListAsync(ct);

            var page = rows.Take(take).ToList();
            var next = rows.Count > take ? Cursor.Encode(page[^1].CreatedAtUtc, page[^1].ProductId) : null;
            return Results.Ok(new
            {
                items = page.Select(r => new
                {
                    r.ProductId, r.Name, r.Slug, r.GarmentType, ImageUrl = r.Image,
                    Colors = r.Variants.Select(v => v.Color).Where(c => c != null).Distinct().ToList(),
                    PriceFromMinor = r.Variants.Min(v => v.PriceMinor),
                    CurrencyCode = r.Variants[0].CurrencyCode,
                    Sizes = r.Variants.Select(v => v.Size).Where(s => s != null).Distinct().ToList()
                }),
                nextCursor = next
            });
        });

        g.MapGet("/products/{slug}", async (string slug, PlatformDbContext db, CancellationToken ct) =>
        {
            var s = slug.Trim().ToLowerInvariant();
            var p = await db.Products.AsNoTracking().Include(x => x.Variants).Include(x => x.Images).Include(x => x.Category)
                .FirstOrDefaultAsync(x => x.Slug == s && x.Status == ProductStatus.Active, ct);
            var variants = p?.Variants.Where(v => v.IsActive).OrderBy(v => v.PriceMinor).ToList();
            if (p is null || variants is not { Count: > 0 }) return Results.NotFound();
            var ids = variants.Select(v => v.VariantId).ToList();
            var available = await db.InventoryItems.AsNoTracking().Where(i => ids.Contains(i.VariantId))
                .ToDictionaryAsync(i => i.VariantId, i => i.OnHand - i.Reserved, ct);
            return Results.Ok(new
            {
                p.ProductId, p.Name, p.Slug, p.Description, p.GarmentType,
                Category = p.Category is null ? null : new { p.Category.Name, p.Category.Slug },
                Variants = variants.Select(v => new { v.VariantId, v.Sku, v.Size, v.Color, v.PriceMinor, v.CompareAtPriceMinor, v.CurrencyCode, InStock = available.GetValueOrDefault(v.VariantId) > 0 }),
                Images = p.Images.OrderBy(i => i.SortOrder).Select(i => new { i.Url, i.AltText })
            });
        });

        return app;
    }
}
