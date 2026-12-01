using Platform.BuildingBlocks.TenantContext;

namespace Platform.Modules.Inventory.Domain;

public enum StockReason : byte { Receive = 1, Correction = 2, Damage = 3, Return = 4, Sale = 5 }
public enum ReservationStatus : byte { Active = 0, Committed = 1, Released = 2, Expired = 3 }

/// <summary>Current stock of one variant (single location in v1). Available = OnHand - Reserved.
/// Changed only through atomic conditional updates; the database also enforces 0 &lt;= Reserved &lt;= OnHand.</summary>
public sealed class InventoryItem : ITenantOwned
{
    public Guid VariantId { get; set; }
    public Guid TenantId { get; set; }
    public int OnHand { get; set; }
    public int Reserved { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

/// <summary>Append-only ledger: every change of OnHand is a row with a reason. Rows are never updated or deleted.</summary>
public sealed class StockMovement : ITenantOwned
{
    public Guid MovementId { get; set; }
    public Guid TenantId { get; set; }
    public Guid VariantId { get; set; }
    public int Delta { get; set; }
    public StockReason Reason { get; set; }
    public string? Reference { get; set; }
    public string? Note { get; set; }
    public Guid? CreatedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

/// <summary>Stock held for a shopper during checkout. Expires automatically; committed when the order is placed.</summary>
public sealed class StockReservation : ITenantOwned
{
    public Guid ReservationId { get; set; }
    public Guid TenantId { get; set; }
    public Guid VariantId { get; set; }
    public int Quantity { get; set; }
    public ReservationStatus Status { get; set; }
    public Guid? OrderId { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
