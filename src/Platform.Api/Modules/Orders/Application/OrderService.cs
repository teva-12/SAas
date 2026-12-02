using Microsoft.EntityFrameworkCore;
using Platform.Infrastructure.Persistence;
using Platform.Modules.Inventory.Application;
using Platform.Modules.Orders.Domain;

namespace Platform.Modules.Orders.Application;

public enum TransitionOutcome { Ok, NotFound, InvalidTransition, Conflict }

/// <summary>Order lifecycle for cash on delivery. Cancelling or receiving a return puts the stock back, in the same transaction.</summary>
public sealed class OrderService(PlatformDbContext db, InventoryService inventory, TimeProvider clock)
{
    private static readonly Dictionary<OrderStatus, OrderStatus[]> Allowed = new()
    {
        [OrderStatus.Placed] = [OrderStatus.Confirmed, OrderStatus.Cancelled],
        [OrderStatus.Confirmed] = [OrderStatus.Shipped, OrderStatus.Cancelled],
        [OrderStatus.Shipped] = [OrderStatus.Delivered, OrderStatus.DeliveryFailed],
        [OrderStatus.DeliveryFailed] = [OrderStatus.Returned],
        [OrderStatus.Delivered] = [OrderStatus.Returned],
    };

    public async Task<TransitionOutcome> TransitionAsync(Guid orderId, OrderStatus target, Guid? actor, string? note, CancellationToken ct)
    {
        var order = await db.Orders.Include(o => o.Lines).FirstOrDefaultAsync(o => o.OrderId == orderId, ct);
        if (order is null) return TransitionOutcome.NotFound;
        if (!Allowed.TryGetValue(order.Status, out var next) || !next.Contains(target)) return TransitionOutcome.InvalidTransition;

        var now = clock.GetUtcNow().UtcDateTime;
        var from = order.Status;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        order.Status = target;
        order.UpdatedAtUtc = now;
        switch (target)
        {
            case OrderStatus.Confirmed: order.ConfirmedAtUtc = now; break;
            case OrderStatus.Shipped: order.ShippedAtUtc = now; break;
            case OrderStatus.Delivered: order.DeliveredAtUtc = now; break;
            case OrderStatus.Cancelled: order.CancelledAtUtc = now; order.CancelReason = note; break;
        }
        if (target is OrderStatus.Cancelled or OrderStatus.Returned)
            foreach (var l in order.Lines)
                await inventory.RestockAsync(l.VariantId, l.Quantity, order.OrderId, now, ct);

        db.OrderEvents.Add(new OrderEvent { EventId = Guid.NewGuid(), OrderId = order.OrderId, FromStatus = from, ToStatus = target, ActorUserId = actor, Note = note, CreatedAtUtc = now });
        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException) { return TransitionOutcome.Conflict; } // two people acted at once: the transaction rolls back
        return TransitionOutcome.Ok;
    }

    public async Task<TransitionOutcome> MarkCashCollectedAsync(Guid orderId, Guid? actor, CancellationToken ct)
    {
        var order = await db.Orders.FirstOrDefaultAsync(o => o.OrderId == orderId, ct);
        if (order is null) return TransitionOutcome.NotFound;
        if (order.Status != OrderStatus.Delivered || order.CashCollectedAtUtc is not null) return TransitionOutcome.InvalidTransition;

        var now = clock.GetUtcNow().UtcDateTime;
        order.CashCollectedAtUtc = now;
        order.UpdatedAtUtc = now;
        db.OrderEvents.Add(new OrderEvent { EventId = Guid.NewGuid(), OrderId = orderId, FromStatus = OrderStatus.Delivered, ToStatus = OrderStatus.Delivered, ActorUserId = actor, Note = "Cash collected", CreatedAtUtc = now });
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { return TransitionOutcome.Conflict; }
        return TransitionOutcome.Ok;
    }
}
