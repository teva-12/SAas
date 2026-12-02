using System.Net.Mail;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Platform.BuildingBlocks.TenantContext;
using Platform.Infrastructure.Persistence;
using Platform.Modules.Catalog.Domain;
using Platform.Modules.Inventory.Application;
using Platform.Modules.Inventory.Domain;
using Platform.Modules.Orders.Domain;

namespace Platform.Modules.Orders.Application;

public sealed record CartLineInput(Guid VariantId, int Quantity);
public sealed record CustomerInput(string? Name, string? Phone, string? Email);
public sealed record AddressInput(string? Governorate, string? City, string? Line, string? Notes);
public sealed record CheckoutInput(CustomerInput? Customer, AddressInput? Address, List<CartLineInput>? Items);

public sealed record PricedLine(Guid VariantId, string ProductName, string Sku, string? Size, string? Color,
    long UnitPriceMinor, int Quantity, long LineTotalMinor, string CurrencyCode, int Available)
{
    public bool InStock => Available >= Quantity;
}

public sealed record Quote(List<PricedLine> Lines, long SubtotalMinor, long ShippingMinor, long TotalMinor,
    string? CurrencyCode, List<Guid> Unavailable);

public enum CheckoutOutcome { Created, Replayed, Invalid, UnavailableItems, OutOfStock }

public sealed record CheckoutResult(CheckoutOutcome Outcome, Order? Order = null,
    Dictionary<string, string[]>? Errors = null, List<Guid>? VariantIds = null);

/// <summary>
/// Cash-on-delivery checkout (ADR 0009). Prices always come from the catalogue, never from the client. Order, lines,
/// stock decrement and ledger rows commit in ONE transaction: if any unit is gone, nothing is created.
/// </summary>
public sealed partial class CheckoutService(PlatformDbContext db, InventoryService inventory, ITenantContext tenant, TimeProvider clock)
{
    private const int MaxLines = 30, MaxQuantity = 20;
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    [GeneratedRegex("^01[0125][0-9]{8}$")] private static partial Regex MobileRegex();

    public async Task<Quote> QuoteAsync(IEnumerable<CartLineInput> items, CancellationToken ct)
    {
        // Merge duplicates and fix a deterministic order: concurrent checkouts then lock stock rows in the same order.
        var merged = items.GroupBy(i => i.VariantId).Select(g => new CartLineInput(g.Key, g.Sum(x => x.Quantity)))
            .OrderBy(i => i.VariantId).ToList();
        var ids = merged.Select(m => m.VariantId).ToList();

        var variants = await db.ProductVariants.AsNoTracking()
            .Where(v => ids.Contains(v.VariantId) && v.IsActive && v.Product.Status == ProductStatus.Active)
            .Select(v => new { v.VariantId, ProductName = v.Product.Name, v.Sku, v.Size, v.Color, v.PriceMinor, v.CurrencyCode })
            .ToDictionaryAsync(v => v.VariantId, ct);
        var stock = await db.InventoryItems.AsNoTracking().Where(i => ids.Contains(i.VariantId))
            .ToDictionaryAsync(i => i.VariantId, i => i.OnHand - i.Reserved, ct);

        var lines = new List<PricedLine>();
        var unavailable = new List<Guid>();
        foreach (var m in merged)
        {
            if (!variants.TryGetValue(m.VariantId, out var v)) { unavailable.Add(m.VariantId); continue; }
            lines.Add(new PricedLine(v.VariantId, v.ProductName, v.Sku, v.Size, v.Color, v.PriceMinor, m.Quantity,
                v.PriceMinor * m.Quantity, v.CurrencyCode, stock.GetValueOrDefault(v.VariantId)));
        }

        var subtotal = lines.Sum(l => l.LineTotalMinor);
        var settings = await db.StoreSettings.AsNoTracking().FirstOrDefaultAsync(ct);
        var shipping = lines.Count == 0 || settings is null ? 0
            : settings.FreeShippingOverMinor is { } free && subtotal >= free ? 0 : settings.ShippingFeeMinor;
        return new Quote(lines, subtotal, shipping, subtotal + shipping, lines.FirstOrDefault()?.CurrencyCode, unavailable);
    }

    public static Dictionary<string, string[]> ValidateItems(List<CartLineInput>? items)
    {
        var e = new Dictionary<string, string[]>();
        if (items is null || items.Count == 0) e["items"] = ["Add at least one item."];
        else if (items.Count > MaxLines) e["items"] = [$"At most {MaxLines} lines."];
        else
            for (var i = 0; i < items.Count; i++)
                if (items[i].Quantity < 1 || items[i].Quantity > MaxQuantity)
                    e[$"items[{i}].quantity"] = [$"Quantity must be between 1 and {MaxQuantity}."];
        return e;
    }

    public async Task<CheckoutResult> PlaceOrderAsync(CheckoutInput input, string? idempotencyKey, CancellationToken ct)
    {
        var e = ValidateItems(input.Items);
        var name = input.Customer?.Name?.Trim();
        if (name is null || name.Length is < 2 or > 100) e["customer.name"] = ["Enter the customer's name (2 to 100 characters)."];
        if (!TryNormalizePhone(input.Customer?.Phone, out var phone)) e["customer.phone"] = ["Enter an Egyptian mobile number such as 01012345678."];
        var email = input.Customer?.Email?.Trim();
        if (!string.IsNullOrEmpty(email) && (email.Length > 254 || !MailAddress.TryCreate(email, out var ma) || ma.Address != email))
            e["customer.email"] = ["Enter a valid email address or leave it empty."];
        var gov = input.Address?.Governorate?.Trim(); var city = input.Address?.City?.Trim(); var line = input.Address?.Line?.Trim();
        if (string.IsNullOrEmpty(gov) || gov.Length > 60) e["address.governorate"] = ["Required, at most 60 characters."];
        if (string.IsNullOrEmpty(city) || city.Length > 60) e["address.city"] = ["Required, at most 60 characters."];
        if (line is null || line.Length is < 5 or > 200) e["address.line"] = ["Enter the street address (5 to 200 characters)."];
        if (input.Address?.Notes is { Length: > 300 }) e["address.notes"] = ["At most 300 characters."];
        if (idempotencyKey is { Length: > 64 }) e["Idempotency-Key"] = ["At most 64 characters."];
        if (e.Count > 0) return new CheckoutResult(CheckoutOutcome.Invalid, Errors: e);

        if (idempotencyKey is not null && await FindByKeyAsync(idempotencyKey, ct) is { } already)
            return new CheckoutResult(CheckoutOutcome.Replayed, already);

        var quote = await QuoteAsync(input.Items!, ct);
        if (quote.Unavailable.Count > 0) return new CheckoutResult(CheckoutOutcome.UnavailableItems, VariantIds: quote.Unavailable);

        var now = Now;
        var orderId = Guid.NewGuid();
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        Order? order = null;
        for (var attempt = 0; attempt < 5 && order is null; attempt++)
        {
            var number = (await db.Orders.MaxAsync(o => (int?)o.Number, ct) ?? 1000) + 1;
            var candidate = new Order
            {
                OrderId = orderId, Number = number, Status = OrderStatus.Placed, PaymentMethod = PaymentMethod.CashOnDelivery,
                CustomerName = name!, CustomerPhone = phone, CustomerEmail = string.IsNullOrEmpty(email) ? null : email,
                ShipGovernorate = gov!, ShipCity = city!, ShipAddress = line!, ShipNotes = input.Address?.Notes?.Trim(),
                SubtotalMinor = quote.SubtotalMinor, ShippingMinor = quote.ShippingMinor, TotalMinor = quote.TotalMinor,
                CurrencyCode = quote.CurrencyCode!, IdempotencyKey = idempotencyKey, CreatedAtUtc = now, UpdatedAtUtc = now
            };
            foreach (var l in quote.Lines)
                candidate.Lines.Add(new OrderLine
                {
                    OrderLineId = Guid.NewGuid(), VariantId = l.VariantId, ProductName = l.ProductName, Sku = l.Sku, Size = l.Size,
                    Color = l.Color, UnitPriceMinor = l.UnitPriceMinor, Quantity = l.Quantity, LineTotalMinor = l.LineTotalMinor
                });
            db.Orders.Add(candidate);
            try { await db.SaveChangesAsync(ct); order = candidate; }
            catch (DbUpdateException)
            {
                db.ChangeTracker.Clear();
                if (idempotencyKey is not null && await FindByKeyAsync(idempotencyKey, ct) is { } dup)
                    return new CheckoutResult(CheckoutOutcome.Replayed, dup); // lost a race with the same request
                // otherwise two orders raced for the same number: try the next one
            }
        }
        if (order is null) throw new InvalidOperationException("Could not allocate an order number.");

        var soldOut = new List<Guid>();
        foreach (var l in quote.Lines)
            if (!await inventory.SellAsync(l.VariantId, l.Quantity, orderId, now, ct)) soldOut.Add(l.VariantId);
        if (soldOut.Count > 0) return new CheckoutResult(CheckoutOutcome.OutOfStock, VariantIds: soldOut); // rolls everything back

        db.OrderEvents.Add(new OrderEvent { EventId = Guid.NewGuid(), OrderId = orderId, ToStatus = OrderStatus.Placed, Note = "Placed by the customer", CreatedAtUtc = now });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new CheckoutResult(CheckoutOutcome.Created, order);
    }

    private Task<Order?> FindByKeyAsync(string key, CancellationToken ct) =>
        db.Orders.AsNoTracking().Include(o => o.Lines).FirstOrDefaultAsync(o => o.IdempotencyKey == key, ct);

    private static bool TryNormalizePhone(string? raw, out string phone)
    {
        phone = "";
        if (string.IsNullOrWhiteSpace(raw)) return false;
        var digits = new string(raw.Where(char.IsDigit).ToArray());
        if (digits.StartsWith("0020")) digits = "0" + digits[4..];
        else if (digits.StartsWith("20") && digits.Length == 12) digits = "0" + digits[2..];
        if (!MobileRegex().IsMatch(digits)) return false;
        phone = digits;
        return true;
    }
}
