using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Platform.BuildingBlocks.Authorization;
using Platform.Infrastructure.Persistence;
using Platform.Modules.Catalog.Api;
using Platform.Modules.Identity.Application;
using Platform.Modules.Identity.Infrastructure;
using Platform.Modules.Inventory.Application;
using Platform.Modules.Inventory.Domain;

namespace Platform.Modules.Inventory.Api;

public sealed record AdjustStockRequest(int Delta, string? Reason, string? Note);

public static class InventoryEndpoints
{
    private static readonly HashSet<StockReason> ManualReasons = [StockReason.Receive, StockReason.Correction, StockReason.Damage, StockReason.Return];

    public static IEndpointRouteBuilder MapInventoryEndpoints(this IEndpointRouteBuilder app)
    {
        var m = app.MapGroup("/api/v1/merchant").RequireAuthorization();
        m.MapGet("/inventory", ListInventory).RequirePermission(Permissions.CatalogRead);
        m.MapGet("/variants/{variantId:guid}/stock", GetStock).RequirePermission(Permissions.CatalogRead);
        m.MapGet("/variants/{variantId:guid}/stock/movements", Movements).RequirePermission(Permissions.CatalogRead);
        m.MapPost("/variants/{variantId:guid}/stock/adjust", Adjust).RequirePermission(Permissions.InventoryAdjust);
        return app;
    }

    private static object Dto(StockLevel s) => new { s.VariantId, s.OnHand, s.Reserved, s.Available };

    private static async Task<IResult> ListInventory(string? cursor, int? limit, PlatformDbContext db, CancellationToken ct)
    {
        var take = Math.Clamp(limit ?? 50, 1, 100);
        var query = db.ProductVariants.AsNoTracking().AsQueryable();
        if (cursor is not null)
        {
            if (!Cursor.TryDecode(cursor, out var at, out var afterId)) return Results.Problem(statusCode: 400, title: "Invalid cursor.");
            query = query.Where(v => v.CreatedAtUtc < at || (v.CreatedAtUtc == at && v.VariantId.CompareTo(afterId) < 0));
        }
        var rows = await query.OrderByDescending(v => v.CreatedAtUtc).ThenByDescending(v => v.VariantId)
            .Select(v => new
            {
                v.VariantId, v.ProductId, ProductName = v.Product.Name, v.Sku, v.Size, v.Color, v.IsActive, v.CreatedAtUtc,
                OnHand = db.InventoryItems.Where(i => i.VariantId == v.VariantId).Select(i => (int?)i.OnHand).FirstOrDefault(),
                Reserved = db.InventoryItems.Where(i => i.VariantId == v.VariantId).Select(i => (int?)i.Reserved).FirstOrDefault()
            })
            .Take(take + 1).ToListAsync(ct);
        var page = rows.Take(take).ToList();
        var next = rows.Count > take ? Cursor.Encode(page[^1].CreatedAtUtc, page[^1].VariantId) : null;
        return Results.Ok(new
        {
            items = page.Select(r => new
            {
                r.VariantId, r.ProductId, r.ProductName, r.Sku, r.Size, r.Color, r.IsActive,
                OnHand = r.OnHand ?? 0, Reserved = r.Reserved ?? 0, Available = (r.OnHand ?? 0) - (r.Reserved ?? 0)
            }),
            nextCursor = next
        });
    }

    private static async Task<IResult> GetStock(Guid variantId, InventoryService inv, CancellationToken ct)
    {
        var s = await inv.GetAsync(variantId, ct);
        return s is null ? Results.NotFound() : Results.Ok(Dto(s));
    }

    private static async Task<IResult> Movements(Guid variantId, int? limit, PlatformDbContext db, CancellationToken ct)
    {
        if (!await db.ProductVariants.AnyAsync(v => v.VariantId == variantId, ct)) return Results.NotFound();
        var rows = await db.StockMovements.AsNoTracking().Where(x => x.VariantId == variantId)
            .OrderByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.MovementId)
            .Take(Math.Clamp(limit ?? 50, 1, 200))
            .Select(x => new { x.MovementId, x.Delta, x.Reason, x.Reference, x.Note, x.CreatedByUserId, x.CreatedAtUtc }).ToListAsync(ct);
        return Results.Ok(rows.Select(x => new { x.MovementId, x.Delta, Reason = x.Reason.ToString(), x.Reference, x.Note, x.CreatedByUserId, x.CreatedAtUtc }));
    }

    private static async Task<IResult> Adjust(Guid variantId, AdjustStockRequest req, InventoryService inv, ClaimsPrincipal user, CancellationToken ct)
    {
        var e = new Dictionary<string, string[]>();
        if (req.Delta == 0 || Math.Abs((long)req.Delta) > 1_000_000) e["delta"] = ["A non-zero whole number, at most 1,000,000 in size."];
        if (!Enum.TryParse<StockReason>(req.Reason, true, out var reason) || !ManualReasons.Contains(reason))
            e["reason"] = ["One of: receive, correction, damage, return."];
        if (req.Note is { Length: > 200 }) e["note"] = ["At most 200 characters."];
        if (e.Count > 0) return Results.ValidationProblem(e);

        var outcome = await inv.AdjustAsync(variantId, req.Delta, reason, req.Note?.Trim(), CurrentUser.GetUserId(user), ct);
        if (outcome == AdjustOutcome.VariantNotFound) return Results.NotFound();
        if (outcome == AdjustOutcome.BelowReserved)
            return Results.Problem(statusCode: 409, title: "On-hand cannot drop below the quantity already reserved by shoppers.");
        return Results.Ok(Dto((await inv.GetAsync(variantId, ct))!));
    }
}
