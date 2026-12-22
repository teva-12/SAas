using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Platform.BuildingBlocks.Authorization;
using Platform.BuildingBlocks.TenantContext;
using Platform.Infrastructure.Persistence;
using Platform.Modules.Catalog.Api;
using Platform.Modules.Catalog.Domain;
using Platform.Modules.Identity.Application;
using Platform.Modules.Identity.Infrastructure;
using Platform.Modules.Orders.Application;
using Platform.Modules.Orders.Domain;

namespace Platform.Modules.Orders.Api;

public sealed record QuoteRequest(List<CartLineInput>? Items);
public sealed record CancelRequest(string? Reason);
public sealed record SettingsRequest(long ShippingFeeMinor, long? FreeShippingOverMinor);

public static class OrderEndpoints
{
    public static IEndpointRouteBuilder MapOrderEndpoints(this IEndpointRouteBuilder app)
    {
        // ---- Shopper (anonymous; the store comes from the Host header) ----
        var shop = app.MapGroup("/api/v1/storefront").RequireRateLimiting("checkout");
        shop.MapPost("/cart/quote", Quote);
        shop.MapPost("/checkout", Checkout);

        // ---- Merchant ----
        var m = app.MapGroup("/api/v1/merchant").RequireAuthorization();
        m.MapGet("/orders", ListOrders).RequirePermission(Permissions.OrdersRead);
        m.MapGet("/orders/{id:guid}", GetOrder).RequirePermission(Permissions.OrdersRead);
        m.MapPost("/orders/{id:guid}/confirm", (Guid id, ClaimsPrincipal u, OrderService s, CancellationToken ct) => Move(id, OrderStatus.Confirmed, null, u, s, ct)).RequirePermission(Permissions.OrdersManage);
        m.MapPost("/orders/{id:guid}/ship", (Guid id, ClaimsPrincipal u, OrderService s, CancellationToken ct) => Move(id, OrderStatus.Shipped, null, u, s, ct)).RequirePermission(Permissions.OrdersManage);
        m.MapPost("/orders/{id:guid}/deliver", (Guid id, ClaimsPrincipal u, OrderService s, CancellationToken ct) => Move(id, OrderStatus.Delivered, null, u, s, ct)).RequirePermission(Permissions.OrdersManage);
        m.MapPost("/orders/{id:guid}/delivery-failed", (Guid id, ClaimsPrincipal u, OrderService s, CancellationToken ct) => Move(id, OrderStatus.DeliveryFailed, null, u, s, ct)).RequirePermission(Permissions.OrdersManage);
        m.MapPost("/orders/{id:guid}/returned", (Guid id, ClaimsPrincipal u, OrderService s, CancellationToken ct) => Move(id, OrderStatus.Returned, null, u, s, ct)).RequirePermission(Permissions.OrdersManage);
        m.MapPost("/orders/{id:guid}/cancel", Cancel).RequirePermission(Permissions.OrdersManage);
        m.MapPost("/orders/{id:guid}/cash-collected", CashCollected).RequirePermission(Permissions.OrdersManage);
        m.MapGet("/dashboard", Dashboard).RequirePermission(Permissions.OrdersRead);
        m.MapGet("/settings", GetSettings).RequirePermission(Permissions.CatalogRead);
        m.MapPut("/settings", PutSettings).RequirePermission(Permissions.SettingsManage);
        return app;
    }

    // ---------- Shopper ----------
    private static async Task<IResult> Quote(QuoteRequest req, CheckoutService svc, CancellationToken ct)
    {
        var e = CheckoutService.ValidateItems(req.Items);
        if (e.Count > 0) return Results.ValidationProblem(e);
        var q = await svc.QuoteAsync(req.Items!, ct);
        return Results.Ok(new
        {
            lines = q.Lines.Select(l => new { l.VariantId, l.ProductName, l.Sku, l.Size, l.Color, l.UnitPriceMinor, l.Quantity, l.LineTotalMinor, l.InStock }),
            q.SubtotalMinor, q.ShippingMinor, q.TotalMinor, q.CurrencyCode, unavailable = q.Unavailable
        });
    }

    private static object PublicOrder(Order o) => new
    {
        o.OrderId, o.Number, Status = o.Status.ToString(), PaymentMethod = "cashOnDelivery",
        o.SubtotalMinor, o.ShippingMinor, o.TotalMinor, o.CurrencyCode,
        Lines = o.Lines.Select(l => new { l.ProductName, l.Sku, l.Size, l.Color, l.UnitPriceMinor, l.Quantity, l.LineTotalMinor })
    };

    private static async Task<IResult> Checkout(CheckoutInput req, [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CheckoutService svc, CancellationToken ct)
    {
        var r = await svc.PlaceOrderAsync(req, string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim(), ct);
        return r.Outcome switch
        {
            CheckoutOutcome.Created => Results.Created($"/api/v1/storefront/orders/{r.Order!.Number}", PublicOrder(r.Order)),
            CheckoutOutcome.Replayed => Results.Ok(PublicOrder(r.Order!)),
            CheckoutOutcome.Invalid => Results.ValidationProblem(r.Errors!),
            CheckoutOutcome.UnavailableItems => Results.Problem(statusCode: 422, title: "Some items are no longer available.",
                extensions: new Dictionary<string, object?> { ["variantIds"] = r.VariantIds }),
            _ => Results.Problem(statusCode: 409, title: "Some items just sold out. Nothing was ordered.",
                extensions: new Dictionary<string, object?> { ["variantIds"] = r.VariantIds })
        };
    }

    // ---------- Merchant: orders ----------
    private static async Task<IResult> ListOrders(string? status, string? q, string? cursor, int? limit, PlatformDbContext db, CancellationToken ct)
    {
        var take = Math.Clamp(limit ?? 25, 1, 100);
        var query = db.Orders.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<OrderStatus>(status, true, out var st)) return Results.Problem(statusCode: 400, title: "Unknown status.");
            query = query.Where(o => o.Status == st);
        }
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            if (int.TryParse(term, out var n)) query = query.Where(o => o.Number == n);
            else query = query.Where(o => o.CustomerName.Contains(term) || o.CustomerPhone.Contains(term));
        }
        if (cursor is not null)
        {
            if (!Cursor.TryDecode(cursor, out var at, out var afterId)) return Results.Problem(statusCode: 400, title: "Invalid cursor.");
            query = query.Where(o => o.CreatedAtUtc < at || (o.CreatedAtUtc == at && o.OrderId.CompareTo(afterId) < 0));
        }
        var rows = await query.OrderByDescending(o => o.CreatedAtUtc).ThenByDescending(o => o.OrderId)
            .Select(o => new { o.OrderId, o.Number, o.Status, o.CustomerName, o.CustomerPhone, o.TotalMinor, o.CurrencyCode, o.CreatedAtUtc, Items = o.Lines.Sum(l => l.Quantity) })
            .Take(take + 1).ToListAsync(ct);
        var page = rows.Take(take).ToList();
        var next = rows.Count > take ? Cursor.Encode(page[^1].CreatedAtUtc, page[^1].OrderId) : null;
        return Results.Ok(new
        {
            items = page.Select(o => new { o.OrderId, o.Number, Status = o.Status.ToString(), o.CustomerName, o.CustomerPhone, o.TotalMinor, o.CurrencyCode, o.Items, o.CreatedAtUtc }),
            nextCursor = next
        });
    }

    private static async Task<IResult> GetOrder(Guid id, PlatformDbContext db, CancellationToken ct)
    {
        var o = await db.Orders.AsNoTracking().AsSplitQuery().Include(x => x.Lines).Include(x => x.Events).FirstOrDefaultAsync(x => x.OrderId == id, ct);
        if (o is null) return Results.NotFound();
        return Results.Ok(new
        {
            o.OrderId, o.Number, Status = o.Status.ToString(), PaymentMethod = "cashOnDelivery",
            Customer = new { o.CustomerName, o.CustomerPhone, o.CustomerEmail },
            Address = new { o.ShipGovernorate, o.ShipCity, o.ShipAddress, o.ShipNotes },
            o.SubtotalMinor, o.ShippingMinor, o.TotalMinor, o.CurrencyCode,
            o.CreatedAtUtc, o.ConfirmedAtUtc, o.ShippedAtUtc, o.DeliveredAtUtc, o.CashCollectedAtUtc, o.CancelledAtUtc, o.CancelReason,
            Lines = o.Lines.OrderBy(l => l.ProductName).Select(l => new { l.VariantId, l.ProductName, l.Sku, l.Size, l.Color, l.UnitPriceMinor, l.Quantity, l.LineTotalMinor }),
            Events = o.Events.OrderBy(e => e.CreatedAtUtc).Select(e => new { From = e.FromStatus?.ToString(), To = e.ToStatus.ToString(), e.Note, e.ActorUserId, e.CreatedAtUtc })
        });
    }

    private static async Task<IResult> Move(Guid id, OrderStatus target, string? note, ClaimsPrincipal user, OrderService svc, CancellationToken ct)
    {
        var r = await svc.TransitionAsync(id, target, CurrentUser.GetUserId(user), note, ct);
        return r switch
        {
            TransitionOutcome.Ok => Results.NoContent(),
            TransitionOutcome.NotFound => Results.NotFound(),
            TransitionOutcome.InvalidTransition => Results.Problem(statusCode: 409, title: "This order cannot move to that status from its current status."),
            _ => Results.Problem(statusCode: 409, title: "The order was changed by someone else. Reload and try again.")
        };
    }

    private static async Task<IResult> Cancel(Guid id, CancelRequest req, ClaimsPrincipal user, OrderService svc, CancellationToken ct)
    {
        var reason = req.Reason?.Trim();
        if (string.IsNullOrEmpty(reason) || reason.Length > 200)
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["reason"] = ["A reason is required (at most 200 characters)."] });
        return await Move(id, OrderStatus.Cancelled, reason, user, svc, ct);
    }

    private static async Task<IResult> CashCollected(Guid id, ClaimsPrincipal user, OrderService svc, CancellationToken ct)
    {
        var r = await svc.MarkCashCollectedAsync(id, CurrentUser.GetUserId(user), ct);
        return r switch
        {
            TransitionOutcome.Ok => Results.NoContent(),
            TransitionOutcome.NotFound => Results.NotFound(),
            TransitionOutcome.InvalidTransition => Results.Problem(statusCode: 409, title: "Cash can only be recorded once, after the order is delivered."),
            _ => Results.Problem(statusCode: 409, title: "The order was changed by someone else. Reload and try again.")
        };
    }

    private static async Task<IResult> Dashboard(PlatformDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var byStatus = await db.Orders.AsNoTracking().GroupBy(o => o.Status)
            .Select(g => new { Status = g.Key, Count = g.Count(), Total = g.Sum(o => o.TotalMinor) }).ToListAsync(ct);
        OrderStatus[] counted = [OrderStatus.Placed, OrderStatus.Confirmed, OrderStatus.Shipped, OrderStatus.Delivered];
        var sales = byStatus.Where(x => counted.Contains(x.Status)).Sum(x => x.Total);
        var cashToCollect = await db.Orders.AsNoTracking().Where(o => o.Status == OrderStatus.Delivered && o.CashCollectedAtUtc == null)
            .SumAsync(o => (long?)o.TotalMinor, ct) ?? 0;
        var since = now.Date.AddDays(-13);
        var daily = await db.Orders.AsNoTracking().Where(o => o.CreatedAtUtc >= since && o.Status != OrderStatus.Cancelled)
            .GroupBy(o => o.CreatedAtUtc.Date).Select(g => new { Day = g.Key, Orders = g.Count(), Sales = g.Sum(o => o.TotalMinor) })
            .OrderBy(x => x.Day).ToListAsync(ct);
        var activeProducts = await db.Products.CountAsync(p => p.Status == ProductStatus.Active, ct);
        var lowStock = await db.InventoryItems.CountAsync(i => i.OnHand - i.Reserved <= 3, ct);
        var recent = await db.Orders.AsNoTracking().OrderByDescending(o => o.CreatedAtUtc).Take(5)
            .Select(o => new { o.OrderId, o.Number, o.Status, o.CustomerName, o.TotalMinor, o.CurrencyCode, o.CreatedAtUtc }).ToListAsync(ct);
        return Results.Ok(new
        {
            byStatus = byStatus.Select(x => new { Status = x.Status.ToString(), x.Count, TotalMinor = x.Total }),
            SalesMinor = sales, CashToCollectMinor = cashToCollect, ActiveProducts = activeProducts, LowStockVariants = lowStock,
            daily = daily.Select(x => new { Day = x.Day.ToString("yyyy-MM-dd"), x.Orders, SalesMinor = x.Sales }),
            recent = recent.Select(o => new { o.OrderId, o.Number, Status = o.Status.ToString(), o.CustomerName, o.TotalMinor, o.CurrencyCode, o.CreatedAtUtc })
        });
    }

    // ---------- Merchant: settings ----------
    private static async Task<IResult> GetSettings(PlatformDbContext db, CancellationToken ct)
    {
        var s = await db.StoreSettings.AsNoTracking().FirstOrDefaultAsync(ct);
        return Results.Ok(new { ShippingFeeMinor = s?.ShippingFeeMinor ?? 0, s?.FreeShippingOverMinor });
    }

    private static async Task<IResult> PutSettings(SettingsRequest req, PlatformDbContext db, ITenantContext tenant, TimeProvider clock, CancellationToken ct)
    {
        var e = new Dictionary<string, string[]>();
        if (req.ShippingFeeMinor < 0 || req.ShippingFeeMinor > CatalogRules.MaxPriceMinor) e["shippingFeeMinor"] = ["A non-negative amount in minor units."];
        if (req.FreeShippingOverMinor is { } f && (f < 1 || f > CatalogRules.MaxPriceMinor)) e["freeShippingOverMinor"] = ["A positive amount, or leave it empty."];
        if (e.Count > 0) return Results.ValidationProblem(e);

        var now = clock.GetUtcNow().UtcDateTime;
        var s = await db.StoreSettings.FirstOrDefaultAsync(ct);
        if (s is null)
        {
            s = new StoreSettings { TenantId = tenant.TenantId ?? throw new TenantNotResolvedException() };
            db.StoreSettings.Add(s);
        }
        s.ShippingFeeMinor = req.ShippingFeeMinor; s.FreeShippingOverMinor = req.FreeShippingOverMinor; s.UpdatedAtUtc = now;
        await db.SaveChangesAsync(ct);
        return Results.Ok(new { s.ShippingFeeMinor, s.FreeShippingOverMinor });
    }
}
