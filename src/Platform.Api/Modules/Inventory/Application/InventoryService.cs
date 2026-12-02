using Microsoft.EntityFrameworkCore;
using Platform.Infrastructure.Persistence;
using Platform.Modules.Inventory.Domain;

namespace Platform.Modules.Inventory.Application;

public sealed record StockLevel(Guid VariantId, int OnHand, int Reserved)
{
    public int Available => OnHand - Reserved;
}

public enum AdjustOutcome { Ok, VariantNotFound, BelowReserved }

/// <summary>
/// Stock integrity rules (ADR 0008): quantities change only through single-statement conditional updates
/// (WHERE OnHand - Reserved >= @qty), so two shoppers can never reserve the same last unit, with no locks held
/// in application code. A reservation is "claimed" by an atomic status update before its quantity is released or
/// sold, so retries and races cannot double-count. All steps of one operation share a transaction.
/// Runs in the current tenant context: with no tenant, every query matches nothing and the operation fails closed.
/// </summary>
public sealed class InventoryService(PlatformDbContext db, TimeProvider clock)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<StockLevel?> GetAsync(Guid variantId, CancellationToken ct)
    {
        if (!await db.ProductVariants.AnyAsync(v => v.VariantId == variantId, ct)) return null;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await ExpireDueAsync(variantId, Now, ct); // lazy clean-up keeps the numbers honest without a global job
        await tx.CommitAsync(ct);
        var item = await db.InventoryItems.AsNoTracking().FirstOrDefaultAsync(i => i.VariantId == variantId, ct);
        return new StockLevel(variantId, item?.OnHand ?? 0, item?.Reserved ?? 0);
    }

    public async Task<AdjustOutcome> AdjustAsync(Guid variantId, int delta, StockReason reason, string? note, Guid? userId, CancellationToken ct)
    {
        if (delta == 0) throw new ArgumentOutOfRangeException(nameof(delta));
        if (!await db.ProductVariants.AnyAsync(v => v.VariantId == variantId, ct)) return AdjustOutcome.VariantNotFound;

        var now = Now;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await EnsureItemAsync(variantId, now, ct);

        // Never let on-hand drop below what is already promised to shoppers.
        var rows = await db.InventoryItems
            .Where(i => i.VariantId == variantId && i.OnHand + delta >= i.Reserved)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.OnHand, i => i.OnHand + delta).SetProperty(i => i.UpdatedAtUtc, now), ct);
        if (rows == 0) return AdjustOutcome.BelowReserved; // transaction rolls back on dispose

        db.StockMovements.Add(new StockMovement
        {
            MovementId = Guid.NewGuid(), VariantId = variantId, Delta = delta, Reason = reason,
            Note = note, CreatedByUserId = userId, CreatedAtUtc = now
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return AdjustOutcome.Ok;
    }

    /// <summary>Holds stock for a shopper. Returns the reservation id, or null when not enough is available.</summary>
    public async Task<Guid?> ReserveAsync(Guid variantId, int quantity, TimeSpan ttl, CancellationToken ct)
    {
        if (quantity < 1) throw new ArgumentOutOfRangeException(nameof(quantity));
        var now = Now;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await ExpireDueAsync(variantId, now, ct);

        var rows = await db.InventoryItems
            .Where(i => i.VariantId == variantId && i.OnHand - i.Reserved >= quantity)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.Reserved, i => i.Reserved + quantity).SetProperty(i => i.UpdatedAtUtc, now), ct);
        if (rows == 0) return null;

        var reservation = new StockReservation
        {
            ReservationId = Guid.NewGuid(), VariantId = variantId, Quantity = quantity,
            Status = ReservationStatus.Active, CreatedAtUtc = now, ExpiresAtUtc = now.Add(ttl)
        };
        db.StockReservations.Add(reservation);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return reservation.ReservationId;
    }

    /// <summary>Gives a reservation back (shopper left, payment failed). Returns false if it was no longer active.</summary>
    public async Task<bool> ReleaseAsync(Guid reservationId, CancellationToken ct)
    {
        var r = await db.StockReservations.AsNoTracking().Where(x => x.ReservationId == reservationId)
            .Select(x => new { x.VariantId, x.Quantity }).FirstOrDefaultAsync(ct);
        if (r is null) return false;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var claimed = await db.StockReservations
            .Where(x => x.ReservationId == reservationId && x.Status == ReservationStatus.Active)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, ReservationStatus.Released), ct);
        if (claimed == 0) return false;
        await db.InventoryItems.Where(i => i.VariantId == r.VariantId)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.Reserved, i => i.Reserved - r.Quantity), ct);
        await tx.CommitAsync(ct);
        return true;
    }

    /// <summary>Turns a live reservation into a sale when the order is placed. False if it expired or was already used.</summary>
    public async Task<bool> CommitAsync(Guid reservationId, Guid orderId, CancellationToken ct)
    {
        var now = Now;
        var r = await db.StockReservations.AsNoTracking().Where(x => x.ReservationId == reservationId)
            .Select(x => new { x.VariantId, x.Quantity }).FirstOrDefaultAsync(ct);
        if (r is null) return false;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var claimed = await db.StockReservations
            .Where(x => x.ReservationId == reservationId && x.Status == ReservationStatus.Active && x.ExpiresAtUtc > now)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, ReservationStatus.Committed).SetProperty(x => x.OrderId, orderId), ct);
        if (claimed == 0) return false;

        await db.InventoryItems.Where(i => i.VariantId == r.VariantId)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.OnHand, i => i.OnHand - r.Quantity)
                                      .SetProperty(i => i.Reserved, i => i.Reserved - r.Quantity)
                                      .SetProperty(i => i.UpdatedAtUtc, now), ct);
        db.StockMovements.Add(new StockMovement
        {
            MovementId = Guid.NewGuid(), VariantId = r.VariantId, Delta = -r.Quantity, Reason = StockReason.Sale,
            Reference = orderId.ToString(), CreatedAtUtc = now
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }

    /// <summary>Sells units straight from available stock. Must run inside the caller's transaction, which also saves the ledger row.
    /// False when not enough is available: the caller then rolls everything back.</summary>
    public async Task<bool> SellAsync(Guid variantId, int quantity, Guid orderId, DateTime now, CancellationToken ct)
    {
        var rows = await db.InventoryItems.Where(i => i.VariantId == variantId && i.OnHand - i.Reserved >= quantity)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.OnHand, i => i.OnHand - quantity).SetProperty(i => i.UpdatedAtUtc, now), ct);
        if (rows == 0) return false;
        db.StockMovements.Add(new StockMovement
        {
            MovementId = Guid.NewGuid(), VariantId = variantId, Delta = -quantity, Reason = StockReason.Sale,
            Reference = orderId.ToString(), CreatedAtUtc = now
        });
        return true;
    }

    /// <summary>Puts units back after a cancellation or return. Must run inside the caller's transaction.</summary>
    public async Task RestockAsync(Guid variantId, int quantity, Guid orderId, DateTime now, CancellationToken ct)
    {
        var rows = await db.InventoryItems.Where(i => i.VariantId == variantId)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.OnHand, i => i.OnHand + quantity).SetProperty(i => i.UpdatedAtUtc, now), ct);
        if (rows == 0) throw new InvalidOperationException("Cannot restock a variant that has no stock record.");
        db.StockMovements.Add(new StockMovement
        {
            MovementId = Guid.NewGuid(), VariantId = variantId, Delta = quantity, Reason = StockReason.Return,
            Reference = orderId.ToString(), CreatedAtUtc = now
        });
    }

    // Must run inside the caller's transaction.
    private async Task ExpireDueAsync(Guid variantId, DateTime now, CancellationToken ct)
    {
        var due = await db.StockReservations.AsNoTracking()
            .Where(r => r.VariantId == variantId && r.Status == ReservationStatus.Active && r.ExpiresAtUtc <= now)
            .Select(r => new { r.ReservationId, r.Quantity }).ToListAsync(ct);
        foreach (var d in due)
        {
            var claimed = await db.StockReservations
                .Where(r => r.ReservationId == d.ReservationId && r.Status == ReservationStatus.Active)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, ReservationStatus.Expired), ct);
            if (claimed == 1)
                await db.InventoryItems.Where(i => i.VariantId == variantId)
                    .ExecuteUpdateAsync(s => s.SetProperty(i => i.Reserved, i => i.Reserved - d.Quantity), ct);
        }
    }

    private async Task EnsureItemAsync(Guid variantId, DateTime now, CancellationToken ct)
    {
        if (await db.InventoryItems.AnyAsync(i => i.VariantId == variantId, ct)) return;
        db.InventoryItems.Add(new InventoryItem { VariantId = variantId, OnHand = 0, Reserved = 0, UpdatedAtUtc = now });
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { db.ChangeTracker.Clear(); } // a concurrent request created it first: fine
    }
}
