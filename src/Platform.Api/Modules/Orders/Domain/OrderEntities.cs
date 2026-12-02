using Platform.BuildingBlocks.TenantContext;

namespace Platform.Modules.Orders.Domain;

public enum OrderStatus : byte { Placed = 0, Confirmed = 1, Shipped = 2, Delivered = 3, Cancelled = 4, DeliveryFailed = 5, Returned = 6 }
public enum PaymentMethod : byte { CashOnDelivery = 1 }

public sealed class Order : ITenantOwned
{
    public Guid OrderId { get; set; }
    public Guid TenantId { get; set; }
    public int Number { get; set; }                       // per-store, starts at 1001
    public OrderStatus Status { get; set; }
    public PaymentMethod PaymentMethod { get; set; }
    public required string CustomerName { get; set; }
    public required string CustomerPhone { get; set; }
    public string? CustomerEmail { get; set; }
    public required string ShipGovernorate { get; set; }
    public required string ShipCity { get; set; }
    public required string ShipAddress { get; set; }
    public string? ShipNotes { get; set; }
    public long SubtotalMinor { get; set; }
    public long ShippingMinor { get; set; }
    public long TotalMinor { get; set; }
    public required string CurrencyCode { get; set; }
    public string? IdempotencyKey { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public DateTime? ConfirmedAtUtc { get; set; }
    public DateTime? ShippedAtUtc { get; set; }
    public DateTime? DeliveredAtUtc { get; set; }
    public DateTime? CashCollectedAtUtc { get; set; }
    public DateTime? CancelledAtUtc { get; set; }
    public string? CancelReason { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public List<OrderLine> Lines { get; set; } = [];
    public List<OrderEvent> Events { get; set; } = [];
}

/// <summary>A snapshot of what was sold: name, SKU and price are copied so later catalogue edits never rewrite history.</summary>
public sealed class OrderLine : ITenantOwned
{
    public Guid OrderLineId { get; set; }
    public Guid TenantId { get; set; }
    public Guid OrderId { get; set; }
    public Order Order { get; set; } = null!;
    public Guid VariantId { get; set; }
    public required string ProductName { get; set; }
    public required string Sku { get; set; }
    public string? Size { get; set; }
    public string? Color { get; set; }
    public long UnitPriceMinor { get; set; }
    public int Quantity { get; set; }
    public long LineTotalMinor { get; set; }
}

/// <summary>Append-only audit trail of everything that happened to an order.</summary>
public sealed class OrderEvent : ITenantOwned
{
    public Guid EventId { get; set; }
    public Guid TenantId { get; set; }
    public Guid OrderId { get; set; }
    public Order Order { get; set; } = null!;
    public OrderStatus? FromStatus { get; set; }
    public OrderStatus ToStatus { get; set; }
    public Guid? ActorUserId { get; set; }
    public string? Note { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public sealed class StoreSettings : ITenantOwned
{
    public Guid TenantId { get; set; }
    public long ShippingFeeMinor { get; set; }
    public long? FreeShippingOverMinor { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}
