using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Modules.Audit.Domain;
using Platform.Modules.Catalog.Domain;
using Platform.Modules.Identity.Domain;
using Platform.Modules.Inventory.Domain;
using Platform.Modules.Orders.Domain;
using Platform.Modules.Tenancy.Domain;

namespace Platform.Infrastructure.Persistence;

public sealed class TenantConfiguration : IEntityTypeConfiguration<Tenant>
{
    public void Configure(EntityTypeBuilder<Tenant> b)
    {
        b.ToTable("Tenants");
        b.HasKey(x => x.TenantId);
        b.Property(x => x.Slug).HasMaxLength(63).IsRequired();
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.Locale).HasMaxLength(16).IsRequired();
        b.Property(x => x.TimeZoneId).HasMaxLength(64).IsRequired();
        b.Property(x => x.CurrencyCode).HasMaxLength(3).IsFixedLength().IsRequired();
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => x.Slug).IsUnique();
    }
}

public sealed class TenantDomainConfiguration : IEntityTypeConfiguration<TenantDomain>
{
    public void Configure(EntityTypeBuilder<TenantDomain> b)
    {
        b.ToTable("TenantDomains");
        b.HasKey(x => x.TenantDomainId);
        b.Property(x => x.Domain).HasMaxLength(253).IsRequired();
        b.Property(x => x.VerificationToken).HasMaxLength(100).IsRequired();
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.VerifiedAtUtc).HasColumnType("datetime2(3)");
        b.HasOne(x => x.Tenant).WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        // A domain can belong to only one tenant at a time; removed domains free the name up (spec 12.4).
        b.HasIndex(x => x.Domain).IsUnique().HasFilter("[Status] <> 5");
        b.HasIndex(x => new { x.TenantId, x.Status });
    }
}

public sealed class TenantMembershipConfiguration : IEntityTypeConfiguration<TenantMembership>
{
    public void Configure(EntityTypeBuilder<TenantMembership> b)
    {
        b.ToTable("TenantMemberships");
        b.HasKey(x => x.TenantMembershipId);
        b.Property(x => x.RoleCode).HasMaxLength(50).IsRequired();
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)");
        b.HasOne(x => x.Tenant).WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.TenantId, x.UserId }).IsUnique();
        b.HasIndex(x => new { x.UserId, x.Status });
    }
}

// Tenant integrity is enforced in the database too: child rows reference their parent through
// (TenantId, Id) composite keys, so a variant can never point at another tenant's product.
public sealed class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> b)
    {
        b.ToTable("Categories");
        b.HasKey(x => x.CategoryId);
        b.HasAlternateKey(x => new { x.TenantId, x.CategoryId });
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.Slug).HasMaxLength(220).IsRequired();
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Parent).WithMany().HasForeignKey(x => new { x.TenantId, x.ParentId })
            .HasPrincipalKey(x => new { x.TenantId, x.CategoryId }).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.TenantId, x.Slug }).IsUnique();
    }
}

public sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> b)
    {
        b.ToTable("Products");
        b.HasKey(x => x.ProductId);
        b.HasAlternateKey(x => new { x.TenantId, x.ProductId });
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.Slug).HasMaxLength(220).IsRequired();
        b.Property(x => x.GarmentType).HasMaxLength(16);
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.PublishedAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Category).WithMany().HasForeignKey(x => new { x.TenantId, x.CategoryId })
            .HasPrincipalKey(x => new { x.TenantId, x.CategoryId }).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.TenantId, x.Slug }).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.Status, x.CreatedAtUtc }).IsDescending(false, false, true);
        b.HasIndex(x => new { x.TenantId, x.CreatedAtUtc, x.ProductId }).IsDescending(false, true, true); // keyset paging
    }
}

public sealed class ProductVariantConfiguration : IEntityTypeConfiguration<ProductVariant>
{
    public void Configure(EntityTypeBuilder<ProductVariant> b)
    {
        b.ToTable("ProductVariants", t => t.HasCheckConstraint("CK_ProductVariants_Price", "[PriceMinor] > 0"));
        b.HasKey(x => x.VariantId);
        b.HasAlternateKey(x => new { x.TenantId, x.VariantId });
        b.Property(x => x.Sku).HasMaxLength(64).IsRequired();
        b.Property(x => x.Size).HasMaxLength(32);
        b.Property(x => x.Color).HasMaxLength(32);
        b.Property(x => x.CurrencyCode).HasMaxLength(3).IsFixedLength().IsRequired();
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Product).WithMany(p => p.Variants).HasForeignKey(x => new { x.TenantId, x.ProductId })
            .HasPrincipalKey(p => new { p.TenantId, p.ProductId }).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.TenantId, x.Sku }).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.ProductId, x.IsActive });
    }
}

public sealed class ProductImageConfiguration : IEntityTypeConfiguration<ProductImage>
{
    public void Configure(EntityTypeBuilder<ProductImage> b)
    {
        b.ToTable("ProductImages");
        b.HasKey(x => x.ImageId);
        b.Property(x => x.Url).HasMaxLength(2048).IsRequired();
        b.Property(x => x.AltText).HasMaxLength(200);
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)");
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Product).WithMany(p => p.Images).HasForeignKey(x => new { x.TenantId, x.ProductId })
            .HasPrincipalKey(p => new { p.TenantId, p.ProductId }).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.TenantId, x.ProductId, x.SortOrder });
    }
}

public sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> b)
    {
        b.ToTable("Users");
        b.HasKey(x => x.UserId);
        b.Property(x => x.Email).HasMaxLength(254).IsRequired();
        b.Property(x => x.NormalizedEmail).HasMaxLength(254).IsRequired();
        b.Property(x => x.PasswordHash).HasMaxLength(256).IsRequired();
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.LastLoginAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.LockoutEndUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => x.NormalizedEmail).IsUnique();
    }
}

public sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> b)
    {
        b.ToTable("RefreshTokens");
        b.HasKey(x => x.RefreshTokenId);
        b.Property(x => x.TokenHash).HasMaxLength(64).IsFixedLength().IsRequired();
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.ExpiresAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.RevokedAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.RowVersion).IsRowVersion(); // concurrency token: guards parallel refresh with one token
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => x.TokenHash).IsUnique();
        b.HasIndex(x => x.FamilyId);
        b.HasIndex(x => x.UserId);
    }
}

public sealed class InventoryItemConfiguration : IEntityTypeConfiguration<InventoryItem>
{
    public void Configure(EntityTypeBuilder<InventoryItem> b)
    {
        // The database itself refuses stock that goes negative or reserves more than is on hand.
        b.ToTable("InventoryItems", t => t.HasCheckConstraint("CK_InventoryItems_Stock", "[OnHand] >= 0 AND [Reserved] >= 0 AND [Reserved] <= [OnHand]"));
        b.HasKey(x => x.VariantId);
        b.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(3)");
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ProductVariant>().WithMany().HasForeignKey(x => new { x.TenantId, x.VariantId })
            .HasPrincipalKey(v => new { v.TenantId, v.VariantId }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class StockMovementConfiguration : IEntityTypeConfiguration<StockMovement>
{
    public void Configure(EntityTypeBuilder<StockMovement> b)
    {
        b.ToTable("StockMovements", t => t.HasCheckConstraint("CK_StockMovements_Delta", "[Delta] <> 0"));
        b.HasKey(x => x.MovementId);
        b.Property(x => x.Reference).HasMaxLength(64);
        b.Property(x => x.Note).HasMaxLength(200);
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)");
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ProductVariant>().WithMany().HasForeignKey(x => new { x.TenantId, x.VariantId })
            .HasPrincipalKey(v => new { v.TenantId, v.VariantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.TenantId, x.VariantId, x.CreatedAtUtc }).IsDescending(false, false, true);
    }
}

public sealed class StockReservationConfiguration : IEntityTypeConfiguration<StockReservation>
{
    public void Configure(EntityTypeBuilder<StockReservation> b)
    {
        b.ToTable("StockReservations", t => t.HasCheckConstraint("CK_StockReservations_Quantity", "[Quantity] > 0"));
        b.HasKey(x => x.ReservationId);
        b.Property(x => x.ExpiresAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)");
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ProductVariant>().WithMany().HasForeignKey(x => new { x.TenantId, x.VariantId })
            .HasPrincipalKey(v => new { v.TenantId, v.VariantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.TenantId, x.VariantId, x.Status, x.ExpiresAtUtc });
    }
}

public sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> b)
    {
        b.ToTable("Orders", t => t.HasCheckConstraint("CK_Orders_Amounts",
            "[SubtotalMinor] >= 0 AND [ShippingMinor] >= 0 AND [TotalMinor] = [SubtotalMinor] + [ShippingMinor]"));
        b.HasKey(x => x.OrderId);
        b.HasAlternateKey(x => new { x.TenantId, x.OrderId });
        b.Property(x => x.CustomerName).HasMaxLength(100).IsRequired();
        b.Property(x => x.CustomerPhone).HasMaxLength(20).IsRequired();
        b.Property(x => x.CustomerEmail).HasMaxLength(254);
        b.Property(x => x.ShipGovernorate).HasMaxLength(60).IsRequired();
        b.Property(x => x.ShipCity).HasMaxLength(60).IsRequired();
        b.Property(x => x.ShipAddress).HasMaxLength(200).IsRequired();
        b.Property(x => x.ShipNotes).HasMaxLength(300);
        b.Property(x => x.CurrencyCode).HasMaxLength(3).IsFixedLength().IsRequired();
        b.Property(x => x.IdempotencyKey).HasMaxLength(64);
        b.Property(x => x.CancelReason).HasMaxLength(200);
        foreach (var p in new[] { nameof(Order.CreatedAtUtc), nameof(Order.UpdatedAtUtc), nameof(Order.ConfirmedAtUtc), nameof(Order.ShippedAtUtc),
                                  nameof(Order.DeliveredAtUtc), nameof(Order.CashCollectedAtUtc), nameof(Order.CancelledAtUtc) })
            b.Property(p).HasColumnType("datetime2(3)");
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.TenantId, x.Number }).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique().HasFilter("[IdempotencyKey] IS NOT NULL");
        b.HasIndex(x => new { x.TenantId, x.Status, x.CreatedAtUtc }).IsDescending(false, false, true);
        b.HasIndex(x => new { x.TenantId, x.CreatedAtUtc, x.OrderId }).IsDescending(false, true, true);
    }
}

public sealed class OrderLineConfiguration : IEntityTypeConfiguration<OrderLine>
{
    public void Configure(EntityTypeBuilder<OrderLine> b)
    {
        b.ToTable("OrderLines", t => t.HasCheckConstraint("CK_OrderLines_Amounts",
            "[Quantity] > 0 AND [UnitPriceMinor] > 0 AND [LineTotalMinor] = [UnitPriceMinor] * [Quantity]"));
        b.HasKey(x => x.OrderLineId);
        b.Property(x => x.ProductName).HasMaxLength(200).IsRequired();
        b.Property(x => x.Sku).HasMaxLength(64).IsRequired();
        b.Property(x => x.Size).HasMaxLength(32);
        b.Property(x => x.Color).HasMaxLength(32);
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Order).WithMany(o => o.Lines).HasForeignKey(x => new { x.TenantId, x.OrderId })
            .HasPrincipalKey(o => new { o.TenantId, o.OrderId }).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<ProductVariant>().WithMany().HasForeignKey(x => new { x.TenantId, x.VariantId })
            .HasPrincipalKey(v => new { v.TenantId, v.VariantId }).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.TenantId, x.OrderId });
    }
}

public sealed class OrderEventConfiguration : IEntityTypeConfiguration<OrderEvent>
{
    public void Configure(EntityTypeBuilder<OrderEvent> b)
    {
        b.ToTable("OrderEvents");
        b.HasKey(x => x.EventId);
        b.Property(x => x.Note).HasMaxLength(200);
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)");
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Order).WithMany(o => o.Events).HasForeignKey(x => new { x.TenantId, x.OrderId })
            .HasPrincipalKey(o => new { o.TenantId, o.OrderId }).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.TenantId, x.OrderId, x.CreatedAtUtc });
    }
}

public sealed class StoreSettingsConfiguration : IEntityTypeConfiguration<StoreSettings>
{
    public void Configure(EntityTypeBuilder<StoreSettings> b)
    {
        b.ToTable("StoreSettings", t => t.HasCheckConstraint("CK_StoreSettings_Amounts",
            "[ShippingFeeMinor] >= 0 AND ([FreeShippingOverMinor] IS NULL OR [FreeShippingOverMinor] > 0)"));
        b.HasKey(x => x.TenantId);
        b.Property(x => x.TenantId).ValueGeneratedNever();
        b.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(3)");
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class AuditEventConfiguration : IEntityTypeConfiguration<AuditEvent>
{
    public void Configure(EntityTypeBuilder<AuditEvent> b)
    {
        b.ToTable("AuditEvents");
        b.HasKey(x => x.AuditEventId);
        b.Property(x => x.Action).HasMaxLength(64).IsRequired();
        b.Property(x => x.TargetType).HasMaxLength(32);
        b.Property(x => x.TargetId).HasMaxLength(64);
        b.Property(x => x.Detail).HasMaxLength(400);
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)");
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.TenantId, x.CreatedAtUtc, x.AuditEventId }).IsDescending(false, true, true);
    }
}
