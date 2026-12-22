using Microsoft.EntityFrameworkCore;
using Platform.BuildingBlocks.TenantContext;
using Platform.Infrastructure.Persistence;
using Platform.Modules.Catalog.Domain;
using Platform.Modules.Identity.Application;
using Platform.Modules.Identity.Infrastructure;
using Platform.Modules.Inventory.Domain;

namespace Platform.Modules.Catalog.Api;

public static class ProductEndpoints
{
    private const int MaxVariants = 100, MaxImages = 10;

    public static IEndpointRouteBuilder MapMerchantEndpoints(this IEndpointRouteBuilder app)
    {
        var m = app.MapGroup("/api/v1/merchant").RequireAuthorization();

        m.MapGet("/me", (ITenantContext tenant, IMembershipContext membership) => Results.Ok(new
        {
            tenant.TenantId,
            Role = membership.RoleCode,
            Permissions = Roles.PermissionsFor(membership.RoleCode ?? "").Order().ToList()
        }));

        // Categories
        m.MapGet("/categories", ListCategories).RequirePermission(Permissions.CatalogRead);
        m.MapPost("/categories", CreateCategory).RequirePermission(Permissions.CatalogWrite);
        m.MapDelete("/categories/{id:guid}", DeleteCategory).RequirePermission(Permissions.CatalogWrite);

        // Products
        m.MapGet("/products", ListProducts).RequirePermission(Permissions.CatalogRead);
        m.MapGet("/products/{id:guid}", GetProduct).RequirePermission(Permissions.CatalogRead);
        m.MapPost("/products", CreateProduct).RequirePermission(Permissions.CatalogWrite);
        m.MapPut("/products/{id:guid}", UpdateProduct).RequirePermission(Permissions.CatalogWrite);
        m.MapPost("/products/{id:guid}/publish", (Guid id, PlatformDbContext db, TimeProvider c, CancellationToken ct) => SetStatus(id, ProductStatus.Active, db, c, ct)).RequirePermission(Permissions.CatalogWrite);
        m.MapPost("/products/{id:guid}/unpublish", (Guid id, PlatformDbContext db, TimeProvider c, CancellationToken ct) => SetStatus(id, ProductStatus.Draft, db, c, ct)).RequirePermission(Permissions.CatalogWrite);
        m.MapPost("/products/{id:guid}/archive", (Guid id, PlatformDbContext db, TimeProvider c, CancellationToken ct) => SetStatus(id, ProductStatus.Archived, db, c, ct)).RequirePermission(Permissions.CatalogWrite);

        // Variants and images
        m.MapPost("/products/{id:guid}/variants", AddVariant).RequirePermission(Permissions.CatalogWrite);
        m.MapPut("/products/{id:guid}/variants/{variantId:guid}", UpdateVariant).RequirePermission(Permissions.CatalogWrite);
        m.MapDelete("/products/{id:guid}/variants/{variantId:guid}", DeleteVariant).RequirePermission(Permissions.CatalogWrite);
        m.MapPost("/products/{id:guid}/images", AddImage).RequirePermission(Permissions.CatalogWrite);
        m.MapDelete("/products/{id:guid}/images/{imageId:guid}", DeleteImage).RequirePermission(Permissions.CatalogWrite);
        return app;
    }

    private static IResult Conflict(string title) => Results.Problem(statusCode: 409, title: title);
    private static IResult Invalid(string key, string msg) => Results.ValidationProblem(new Dictionary<string, string[]> { [key] = [msg] });
    private static DateTime Now(TimeProvider c) => c.GetUtcNow().UtcDateTime;
    private static Task<string> CurrencyOf(PlatformDbContext db, ITenantContext t, CancellationToken ct)
    {
        var id = t.TenantId ?? throw new TenantNotResolvedException();
        return db.Tenants.Where(x => x.TenantId == id).Select(x => x.CurrencyCode).SingleAsync(ct);
    }

    private static object VariantDto(ProductVariant v) => new { v.VariantId, v.Sku, v.Size, v.Color, v.PriceMinor, v.CompareAtPriceMinor, v.CurrencyCode, v.IsActive };
    private static object ToDetail(Product p) => new
    {
        p.ProductId, p.Name, p.Slug, p.Description, p.GarmentType, Status = p.Status.ToString(), p.CategoryId,
        p.PublishedAtUtc, p.CreatedAtUtc, p.UpdatedAtUtc,
        Variants = p.Variants.OrderBy(v => v.Sku).Select(VariantDto),
        Images = p.Images.OrderBy(i => i.SortOrder).Select(i => new { i.ImageId, i.Url, i.AltText, i.SortOrder })
    };

    // ---- Categories ----
    private static async Task<IResult> ListCategories(PlatformDbContext db, CancellationToken ct) =>
        Results.Ok(await db.Categories.AsNoTracking().OrderBy(c => c.SortOrder).ThenBy(c => c.Name)
            .Select(c => new { c.CategoryId, c.ParentId, c.Name, c.Slug, c.SortOrder }).ToListAsync(ct));

    private static async Task<IResult> CreateCategory(CreateCategoryRequest req, PlatformDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var e = new Dictionary<string, string[]>();
        CatalogRules.Required(e, "name", req.Name, 200);
        var slug = (req.Slug ?? "").Trim().ToLowerInvariant();
        CatalogRules.Slug(e, "slug", slug);
        if (e.Count > 0) return Results.ValidationProblem(e);
        if (req.ParentId is { } pid && !await db.Categories.AnyAsync(c => c.CategoryId == pid, ct)) return Invalid("parentId", "Parent category not found.");
        if (await db.Categories.AnyAsync(c => c.Slug == slug, ct)) return Conflict("A category with this slug already exists.");

        var cat = new Category { CategoryId = Guid.NewGuid(), ParentId = req.ParentId, Name = req.Name!.Trim(), Slug = slug, SortOrder = req.SortOrder, CreatedAtUtc = Now(clock) };
        db.Categories.Add(cat);
        try { await db.SaveChangesAsync(ct); } catch (DbUpdateException) { return Conflict("Could not create the category."); }
        return Results.Created($"/api/v1/merchant/categories/{cat.CategoryId}", new { cat.CategoryId, cat.ParentId, cat.Name, cat.Slug, cat.SortOrder });
    }

    private static async Task<IResult> DeleteCategory(Guid id, PlatformDbContext db, CancellationToken ct)
    {
        var cat = await db.Categories.FirstOrDefaultAsync(c => c.CategoryId == id, ct);
        if (cat is null) return Results.NotFound();
        if (await db.Products.AnyAsync(p => p.CategoryId == id, ct) || await db.Categories.AnyAsync(c => c.ParentId == id, ct))
            return Conflict("The category still has products or sub-categories.");
        db.Categories.Remove(cat);
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    // ---- Products ----
    private static async Task<IResult> ListProducts(string? status, Guid? categoryId, string? q, string? cursor, int? limit,
        PlatformDbContext db, CancellationToken ct)
    {
        var take = Math.Clamp(limit ?? 24, 1, 100);
        var query = db.Products.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<ProductStatus>(status, true, out var st)) return Results.Problem(statusCode: 400, title: "Unknown status.");
            query = query.Where(p => p.Status == st);
        }
        if (categoryId is { } cat) query = query.Where(p => p.CategoryId == cat);
        if (!string.IsNullOrWhiteSpace(q)) { var term = q.Trim(); query = query.Where(p => p.Name.Contains(term) || p.Slug.Contains(term)); }
        if (cursor is not null)
        {
            if (!Cursor.TryDecode(cursor, out var at, out var afterId)) return Results.Problem(statusCode: 400, title: "Invalid cursor.");
            query = query.Where(p => p.CreatedAtUtc < at || (p.CreatedAtUtc == at && p.ProductId.CompareTo(afterId) < 0));
        }

        var rows = await query.OrderByDescending(p => p.CreatedAtUtc).ThenByDescending(p => p.ProductId)
            .Select(p => new
            {
                p.ProductId, p.Name, p.Slug, p.Status, p.CategoryId, p.CreatedAtUtc,
                VariantCount = p.Variants.Count,
                PriceFromMinor = p.Variants.Where(v => v.IsActive).Min(v => (long?)v.PriceMinor)
            })
            .Take(take + 1).ToListAsync(ct);

        var page = rows.Take(take).ToList();
        var next = rows.Count > take ? Cursor.Encode(page[^1].CreatedAtUtc, page[^1].ProductId) : null;
        return Results.Ok(new
        {
            items = page.Select(r => new { r.ProductId, r.Name, r.Slug, Status = r.Status.ToString(), r.CategoryId, r.VariantCount, r.PriceFromMinor, r.CreatedAtUtc }),
            nextCursor = next
        });
    }

    private static async Task<IResult> GetProduct(Guid id, PlatformDbContext db, CancellationToken ct)
    {
        // A product id from another tenant simply does not exist here (the tenant filter hides it): 404, never 403.
        var p = await db.Products.AsNoTracking().Include(x => x.Variants).Include(x => x.Images).FirstOrDefaultAsync(x => x.ProductId == id, ct);
        return p is null ? Results.NotFound() : Results.Ok(ToDetail(p));
    }

    private static async Task<IResult> CreateProduct(CreateProductRequest req, PlatformDbContext db, ITenantContext tenant,
        TimeProvider clock, CancellationToken ct)
    {
        var e = new Dictionary<string, string[]>();
        CatalogRules.Required(e, "name", req.Name, 200);
        var slug = (req.Slug ?? "").Trim().ToLowerInvariant();
        CatalogRules.Slug(e, "slug", slug);
        if (req.Description is { Length: > 20000 }) e["description"] = ["Too long."];
        CatalogRules.GarmentType(e, req.GarmentType);
        var inputs = req.Variants ?? [];
        if (inputs.Count > MaxVariants) e["variants"] = [$"At most {MaxVariants} variants."];
        for (var i = 0; i < inputs.Count && i < MaxVariants; i++)
            CatalogRules.Variant(e, $"variants[{i}]", inputs[i].Sku, inputs[i].Size, inputs[i].Color, inputs[i].PriceMinor, inputs[i].CompareAtPriceMinor, true);
        var skus = inputs.Select(v => v.Sku?.Trim() ?? "").ToList();
        if (skus.Distinct(StringComparer.OrdinalIgnoreCase).Count() != skus.Count) e["variants"] = ["SKUs must be unique."];
        if (e.Count > 0) return Results.ValidationProblem(e);

        if (req.CategoryId is { } cid && !await db.Categories.AnyAsync(c => c.CategoryId == cid, ct)) return Invalid("categoryId", "Category not found.");
        if (await db.Products.AnyAsync(p => p.Slug == slug, ct)) return Conflict("A product with this slug already exists.");
        if (skus.Count > 0 && await db.ProductVariants.AnyAsync(v => skus.Contains(v.Sku), ct)) return Conflict("One of the SKUs is already in use.");

        var currency = await CurrencyOf(db, tenant, ct);
        var now = Now(clock);
        var product = new Product
        {
            ProductId = Guid.NewGuid(), CategoryId = req.CategoryId, Name = req.Name!.Trim(), Slug = slug,
            Description = req.Description, GarmentType = req.GarmentType, Status = ProductStatus.Draft, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        foreach (var v in inputs)
            product.Variants.Add(new ProductVariant
            {
                VariantId = Guid.NewGuid(), Sku = v.Sku!.Trim(), Size = v.Size?.Trim(), Color = v.Color?.Trim(),
                PriceMinor = v.PriceMinor, CompareAtPriceMinor = v.CompareAtPriceMinor, CurrencyCode = currency,
                CreatedAtUtc = now, UpdatedAtUtc = now
            });
        db.Products.Add(product); // TenantId is stamped on the product and on every variant by PlatformDbContext
        try { await db.SaveChangesAsync(ct); } catch (DbUpdateException) { return Conflict("Could not create the product. The slug or a SKU may have just been taken."); }
        return Results.Created($"/api/v1/merchant/products/{product.ProductId}", ToDetail(product));
    }

    private static async Task<IResult> UpdateProduct(Guid id, UpdateProductRequest req, PlatformDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var e = new Dictionary<string, string[]>();
        CatalogRules.Required(e, "name", req.Name, 200);
        if (req.Description is { Length: > 20000 }) e["description"] = ["Too long."];
        CatalogRules.GarmentType(e, req.GarmentType);
        if (e.Count > 0) return Results.ValidationProblem(e);
        var p = await db.Products.FirstOrDefaultAsync(x => x.ProductId == id, ct);
        if (p is null) return Results.NotFound();
        if (req.CategoryId is { } cid && !await db.Categories.AnyAsync(c => c.CategoryId == cid, ct)) return Invalid("categoryId", "Category not found.");
        p.Name = req.Name!.Trim(); p.Description = req.Description; p.GarmentType = req.GarmentType; p.CategoryId = req.CategoryId; p.UpdatedAtUtc = Now(clock);
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    private static async Task<IResult> SetStatus(Guid id, ProductStatus target, PlatformDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var p = await db.Products.Include(x => x.Variants).FirstOrDefaultAsync(x => x.ProductId == id, ct);
        if (p is null) return Results.NotFound();
        if (target == ProductStatus.Active && !p.Variants.Any(v => v.IsActive)) return Conflict("Add at least one active variant before publishing.");
        var now = Now(clock);
        p.Status = target;
        if (target == ProductStatus.Active) p.PublishedAtUtc ??= now;
        p.UpdatedAtUtc = now;
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    // ---- Variants ----
    private static async Task<IResult> AddVariant(Guid id, VariantInput req, PlatformDbContext db, ITenantContext tenant, TimeProvider clock, CancellationToken ct)
    {
        var e = new Dictionary<string, string[]>();
        CatalogRules.Variant(e, "", req.Sku, req.Size, req.Color, req.PriceMinor, req.CompareAtPriceMinor, true);
        if (e.Count > 0) return Results.ValidationProblem(e);
        if (!await db.Products.AnyAsync(p => p.ProductId == id, ct)) return Results.NotFound();
        if (await db.ProductVariants.CountAsync(v => v.ProductId == id, ct) >= MaxVariants) return Conflict($"At most {MaxVariants} variants per product.");
        var sku = req.Sku!.Trim();
        if (await db.ProductVariants.AnyAsync(v => v.Sku == sku, ct)) return Conflict("This SKU is already in use.");

        var now = Now(clock);
        var v = new ProductVariant
        {
            VariantId = Guid.NewGuid(), ProductId = id, Sku = sku, Size = req.Size?.Trim(), Color = req.Color?.Trim(),
            PriceMinor = req.PriceMinor, CompareAtPriceMinor = req.CompareAtPriceMinor,
            CurrencyCode = await CurrencyOf(db, tenant, ct), CreatedAtUtc = now, UpdatedAtUtc = now
        };
        db.ProductVariants.Add(v);
        try { await db.SaveChangesAsync(ct); } catch (DbUpdateException) { return Conflict("This SKU is already in use."); }
        return Results.Created($"/api/v1/merchant/products/{id}", VariantDto(v));
    }

    private static async Task<bool> WouldLeaveActiveProductWithoutVariants(PlatformDbContext db, Guid productId, Guid variantId, CancellationToken ct) =>
        await db.Products.AnyAsync(p => p.ProductId == productId && p.Status == ProductStatus.Active, ct)
        && !await db.ProductVariants.AnyAsync(v => v.ProductId == productId && v.VariantId != variantId && v.IsActive, ct);

    private static async Task<IResult> UpdateVariant(Guid id, Guid variantId, UpdateVariantRequest req, PlatformDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var e = new Dictionary<string, string[]>();
        CatalogRules.Variant(e, "", null, req.Size, req.Color, req.PriceMinor, req.CompareAtPriceMinor, false);
        if (e.Count > 0) return Results.ValidationProblem(e);
        var v = await db.ProductVariants.FirstOrDefaultAsync(x => x.VariantId == variantId && x.ProductId == id, ct);
        if (v is null) return Results.NotFound();
        if (!req.IsActive && v.IsActive && await WouldLeaveActiveProductWithoutVariants(db, id, variantId, ct))
            return Conflict("Unpublish the product before deactivating its last active variant.");
        v.Size = req.Size?.Trim(); v.Color = req.Color?.Trim(); v.PriceMinor = req.PriceMinor;
        v.CompareAtPriceMinor = req.CompareAtPriceMinor; v.IsActive = req.IsActive; v.UpdatedAtUtc = Now(clock);
        await db.SaveChangesAsync(ct);
        return Results.Ok(VariantDto(v));
    }

    private static async Task<IResult> DeleteVariant(Guid id, Guid variantId, PlatformDbContext db, CancellationToken ct)
    {
        var v = await db.ProductVariants.FirstOrDefaultAsync(x => x.VariantId == variantId && x.ProductId == id, ct);
        if (v is null) return Results.NotFound();
        if (v.IsActive && await WouldLeaveActiveProductWithoutVariants(db, id, variantId, ct))
            return Conflict("Unpublish the product before deleting its last active variant.");
        if (await db.InventoryItems.AnyAsync(i => i.VariantId == variantId, ct))
            return Conflict("This variant has stock history. Deactivate it instead of deleting it.");
        db.ProductVariants.Remove(v); // TODO(orders): once orders reference variants, switch to deactivate-only
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    // ---- Images (URLs for now; real uploads need object storage) ----
    private static async Task<IResult> AddImage(Guid id, AddImageRequest req, PlatformDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var e = new Dictionary<string, string[]>();
        if (!CatalogRules.IsHttpsUrl(req.Url)) e["url"] = ["An absolute https URL (max 2048 characters) is required."];
        if (req.AltText is { Length: > 200 }) e["altText"] = ["At most 200 characters."];
        if (e.Count > 0) return Results.ValidationProblem(e);
        if (!await db.Products.AnyAsync(p => p.ProductId == id, ct)) return Results.NotFound();
        if (await db.ProductImages.CountAsync(i => i.ProductId == id, ct) >= MaxImages) return Conflict($"At most {MaxImages} images per product.");
        var img = new ProductImage { ImageId = Guid.NewGuid(), ProductId = id, Url = req.Url!, AltText = req.AltText, SortOrder = req.SortOrder, CreatedAtUtc = Now(clock) };
        db.ProductImages.Add(img);
        await db.SaveChangesAsync(ct);
        return Results.Created($"/api/v1/merchant/products/{id}", new { img.ImageId, img.Url, img.AltText, img.SortOrder });
    }

    private static async Task<IResult> DeleteImage(Guid id, Guid imageId, PlatformDbContext db, CancellationToken ct)
    {
        var img = await db.ProductImages.FirstOrDefaultAsync(i => i.ImageId == imageId && i.ProductId == id, ct);
        if (img is null) return Results.NotFound();
        db.ProductImages.Remove(img);
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }
}
