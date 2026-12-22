using Microsoft.EntityFrameworkCore;
using Platform.BuildingBlocks.TenantContext;
using Platform.Modules.Catalog.Domain;
using Platform.Modules.Identity.Application;
using Platform.Modules.Identity.Infrastructure;
using Platform.Modules.Inventory.Application;
using Platform.Modules.Inventory.Domain;
using Platform.Modules.Orders.Application;
using Platform.Modules.Orders.Domain;
using Platform.Modules.Tenancy.Domain;
using Platform.Infrastructure.Persistence;

namespace Platform.Infrastructure;

/// <summary>
/// Fills a DEVELOPMENT database with three fictional fashion stores so every screen has something real to show.
/// Everything goes through the same services the API uses (registration, stock, checkout, order lifecycle),
/// so the demo data also exercises the real rules. Safe to run twice: existing stores are skipped.
/// </summary>
public static class DemoSeeder
{
    public const string Password = "Demo#Pass2026";
    private static readonly string[] Sizes = ["S", "M", "L", "XL"];

    private sealed record Item(string Code, string Name, string Slug, string Category, string Garment, long PriceEgp, string[] Colors, string Description);
    private sealed record Shop(string Slug, string Name, string Locale, string OwnerEmail, string Prefix,
        (string Slug, string Name)[] Categories, Item[] Items, long ShippingEgp, long FreeOverEgp);

    private static readonly Shop[] Shops =
    [
        new("nile-atelier", "Nile Atelier", "en", "owner@nile-atelier.demo", "NA",
            [("dresses", "Dresses"), ("tops", "Tops"), ("bottoms", "Skirts and trousers"), ("jackets", "Jackets")],
            [
                new("01", "Wrap Midi Dress", "wrap-midi-dress", "dresses", "dress", 2350, ["Olive", "Rose"], "A soft wrap dress in breathable viscose, cut to move in the heat."),
                new("02", "Tiered Maxi Dress", "tiered-maxi-dress", "dresses", "dress", 2890, ["Sand", "Navy"], "Floor-length tiers with a relaxed waist. Lined, light, easy to dress up."),
                new("03", "Linen Shirt", "linen-shirt", "tops", "top", 1450, ["Sand", "White"], "Washed linen with a relaxed collar. Gets softer every time you wear it."),
                new("04", "Cotton Boxy Tee", "cotton-boxy-tee", "tops", "top", 690, ["Navy", "Black"], "Heavyweight cotton jersey in a clean boxy shape."),
                new("05", "Pleated Skirt", "pleated-skirt", "bottoms", "skirt", 1190, ["Sky", "Black"], "Knife pleats that hold their shape, with a hidden elastic waist."),
                new("06", "Wide-Leg Trousers", "wide-leg-trousers", "bottoms", "pants", 1590, ["Charcoal", "Sand"], "High-rise, fluid and wide. Pockets included."),
                new("07", "Cropped Linen Jacket", "cropped-linen-jacket", "jackets", "top", 2750, ["Ivory", "Olive"], "A cropped, structured jacket in linen blend."),
                new("08", "Relaxed Overshirt", "relaxed-overshirt", "jackets", "top", 1850, ["Clay", "Navy"], "Overshirt weight cotton twill. Wear it open over anything."),
            ], 60, 1500),

        new("cairo-street", "Cairo Street", "en", "owner@cairo-street.demo", "CS",
            [("tees", "Tees and polos"), ("hoodies", "Hoodies"), ("bottoms", "Bottoms"), ("outerwear", "Outerwear")],
            [
                new("01", "Oversized Graphic Tee", "oversized-graphic-tee", "tees", "top", 590, ["Black", "White"], "Oversized fit, soft-washed cotton, screen-printed in Cairo."),
                new("02", "Basic Polo", "basic-polo", "tees", "top", 790, ["Navy", "White"], "Piqué cotton polo with a clean two-button placket."),
                new("03", "Heavyweight Hoodie", "heavyweight-hoodie", "hoodies", "top", 1450, ["Charcoal", "Olive"], "450gsm brushed fleece. Built for cold AC and cold nights."),
                new("04", "Utility Cargo Pants", "utility-cargo-pants", "bottoms", "pants", 1390, ["Khaki", "Black"], "Six pockets, tapered leg, tough cotton canvas."),
                new("05", "Straight Jeans", "straight-jeans", "bottoms", "pants", 1290, ["Indigo"], "Classic straight cut in mid-weight denim."),
                new("06", "Chino Shorts", "chino-shorts", "bottoms", "pants", 890, ["Sand", "Navy"], "Garment-dyed chino with a 7-inch inseam."),
                new("07", "Bomber Jacket", "bomber-jacket", "outerwear", "top", 2450, ["Black", "Olive"], "Light bomber with a ribbed collar and inner pocket."),
                new("08", "Zip Track Jacket", "zip-track-jacket", "outerwear", "top", 1650, ["Navy"], "Track jacket in recycled polyester with a contrast stripe."),
            ], 50, 1200),

        new("zilal-modest", "ظلال | أزياء محتشمة", "ar-EG", "owner@zilal.demo", "ZL",
            [("abayas", "عبايات"), ("dresses", "فساتين"), ("tops", "بلوزات وكارديجان"), ("bottoms", "بناطيل وتنانير")],
            [
                new("01", "عباية كريب سوداء", "black-crepe-abaya", "abayas", "dress", 1890, ["Black", "Navy"], "عباية من الكريب الناعم بقصة مستقيمة وأكمام واسعة، مريحة طوال اليوم."),
                new("02", "عباية مفتوحة بحزام", "open-belted-abaya", "abayas", "dress", 2250, ["Sand", "Olive"], "عباية مفتوحة من الأمام مع حزام يحدد الخصر، تلبس فوق أي إطلالة."),
                new("03", "فستان ماكسي ناعم", "soft-maxi-dress", "dresses", "dress", 2150, ["Rose", "Sage"], "فستان ماكسي بقماش خفيف يسمح بالهواء، مناسب للمناسبات والخروج."),
                new("04", "بلوزة شيفون", "chiffon-blouse", "tops", "top", 950, ["White", "Ivory"], "بلوزة شيفون بأكمام طويلة وياقة مغلقة، تُلبس مع التنانير والبناطيل."),
                new("05", "كارديجان خفيف", "light-cardigan", "tops", "top", 1350, ["Sand", "Charcoal"], "كارديجان ناعم بطول متوسط، خفيف للصيف ودافئ لليالي."),
                new("06", "بنطلون واسع قماش", "wide-fabric-trousers", "bottoms", "pants", 1250, ["Black", "Sand"], "بنطلون واسع الساق بخصر مرتفع وجيوب جانبية."),
                new("07", "تنورة طويلة", "long-skirt", "bottoms", "skirt", 1150, ["Navy", "Clay"], "تنورة طويلة منسدلة بخصر مطاطي مريح."),
            ], 55, 1500),
    ];

    private static readonly (string Name, string Phone, string Gov, string City, string Line)[] Customers =
    [
        ("منى أحمد", "01012345678", "Cairo", "Nasr City", "12 شارع عباس العقاد"),
        ("Omar Hassan", "01123456789", "Giza", "Dokki", "8 Tahrir St, flat 4"),
        ("سارة محمود", "01234567890", "Alexandria", "Smouha", "45 شارع فوزي معاذ"),
        ("Youssef Adel", "01098765432", "Cairo", "Maadi", "Road 9, building 21"),
        ("نور خالد", "01155550123", "Giza", "6th of October", "الحي المتميز، عمارة 14"),
        ("Hana Ibrahim", "01277770456", "Cairo", "New Cairo", "Lotus District, villa 3"),
        ("كريم سامي", "01066661234", "Dakahlia", "Mansoura", "شارع الجمهورية 30"),
        ("Laila Farouk", "01188889999", "Cairo", "Heliopolis", "Korba, 15 Ibrahim Laqqany St"),
    ];

    public static async Task RunAsync(IServiceProvider root, IHostEnvironment env)
    {
        if (!env.IsDevelopment()) throw new InvalidOperationException("Demo data can only be seeded in the Development environment.");
        using (var scope = root.CreateScope())
            await scope.ServiceProvider.GetRequiredService<PlatformDbContext>().Database.MigrateAsync();

        foreach (var shop in Shops) await SeedAsync(root, shop);

        Console.WriteLine();
        Console.WriteLine($"Demo merchants (password for all: {Password}):");
        foreach (var s in Shops) Console.WriteLine($"  {s.OwnerEmail,-28} http://{s.Slug}.localhost:5173");
    }

    private static IServiceScope TenantScope(IServiceProvider root, Guid tenantId)
    {
        var scope = root.CreateScope();
        scope.ServiceProvider.GetRequiredService<ITenantContextSetter>().Set(tenantId, TenantResolutionSource.TrustedBackgroundJob);
        return scope;
    }

    private static async Task SeedAsync(IServiceProvider root, Shop shop)
    {
        Guid userId, tenantId;
        var now = DateTime.UtcNow;
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var db = sp.GetRequiredService<PlatformDbContext>();
            if (await db.Tenants.AnyAsync(t => t.Slug == shop.Slug)) { Console.WriteLine($"{shop.Slug}: already seeded, skipped."); return; }

            var reg = await sp.GetRequiredService<IdentityService>().RegisterAsync(shop.OwnerEmail, Password, default);
            userId = reg.Succeeded ? reg.Value : (await db.Users.FirstAsync(u => u.NormalizedEmail == shop.OwnerEmail)).UserId;
            var tenant = new Tenant
            {
                TenantId = Guid.NewGuid(), Slug = shop.Slug, Name = shop.Name, Status = TenantStatus.Active, Locale = shop.Locale,
                TimeZoneId = "Africa/Cairo", CurrencyCode = "EGP", CreatedAtUtc = now, UpdatedAtUtc = now
            };
            db.Tenants.Add(tenant);
            db.TenantMemberships.Add(new TenantMembership
            {
                TenantMembershipId = Guid.NewGuid(), TenantId = tenant.TenantId, UserId = userId, RoleCode = Roles.Owner,
                Status = MembershipStatus.Active, CreatedAtUtc = now
            });
            await db.SaveChangesAsync();
            tenantId = tenant.TenantId;
        }

        // Catalogue, stock and shipping rules.
        var variantIds = new List<Guid>();
        using (var scope = TenantScope(root, tenantId))
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            var inventory = scope.ServiceProvider.GetRequiredService<InventoryService>();

            var categories = shop.Categories.Select((c, i) => new Category
            { CategoryId = Guid.NewGuid(), Name = c.Name, Slug = c.Slug, SortOrder = i, CreatedAtUtc = now }).ToList();
            db.Categories.AddRange(categories);

            var index = 0;
            foreach (var item in shop.Items)
            {
                var product = new Product
                {
                    ProductId = Guid.NewGuid(), Name = item.Name, Slug = item.Slug, Description = item.Description,
                    CategoryId = categories.First(c => c.Slug == item.Category).CategoryId, GarmentType = item.Garment,
                    Status = ProductStatus.Active, PublishedAtUtc = now, CreatedAtUtc = now.AddMinutes(index), UpdatedAtUtc = now
                };
                foreach (var color in item.Colors)
                    foreach (var size in Sizes)
                    {
                        var price = item.PriceEgp * 100;
                        product.Variants.Add(new ProductVariant
                        {
                            VariantId = Guid.NewGuid(), Sku = $"{shop.Prefix}-{item.Code}-{color[..3].ToUpperInvariant()}-{size}",
                            Size = size, Color = color, PriceMinor = price, CurrencyCode = "EGP",
                            CompareAtPriceMinor = index % 3 == 0 ? price * 5 / 4 : null, CreatedAtUtc = now, UpdatedAtUtc = now
                        });
                    }
                db.Products.Add(product);
                index++;
            }
            db.StoreSettings.Add(new StoreSettings { TenantId = tenantId, ShippingFeeMinor = shop.ShippingEgp * 100, FreeShippingOverMinor = shop.FreeOverEgp * 100, UpdatedAtUtc = now });
            await db.SaveChangesAsync();

            variantIds = await db.ProductVariants.AsNoTracking().Select(v => v.VariantId).ToListAsync();
            var rnd = new Random(shop.Slug.Sum(c => c)); // deterministic: same stock every run
            foreach (var v in variantIds)
            {
                var qty = rnd.Next(100) < 12 ? 0 : rnd.Next(2, 15); // a few sold-out sizes make the demo honest
                if (qty > 0) await inventory.AdjustAsync(v, qty, StockReason.Receive, "Opening stock", userId, default);
            }
        }

        // Orders placed through the real checkout, then moved through the lifecycle.
        var orderIds = new List<Guid>();
        var pick = new Random(42);
        for (var i = 0; i < 14; i++)
        {
            using var scope = TenantScope(root, tenantId);
            var c = Customers[i % Customers.Length];
            var lines = Enumerable.Range(0, pick.Next(1, 3)).Select(_ => new CartLineInput(variantIds[pick.Next(variantIds.Count)], pick.Next(1, 3))).ToList();
            var result = await scope.ServiceProvider.GetRequiredService<CheckoutService>().PlaceOrderAsync(
                new CheckoutInput(new CustomerInput(c.Name, c.Phone, null), new AddressInput(c.Gov, c.City, c.Line, null), lines), null, default);
            if (result.Outcome == CheckoutOutcome.Created) orderIds.Add(result.Order!.OrderId);
        }

        for (var j = 0; j < orderIds.Count; j++)
        {
            using var scope = TenantScope(root, tenantId);
            var orders = scope.ServiceProvider.GetRequiredService<OrderService>();
            var id = orderIds[j];
            switch (j % 7)
            {
                case 1: await orders.TransitionAsync(id, OrderStatus.Confirmed, userId, null, default); break;
                case 2: await Steps(orders, id, userId, OrderStatus.Confirmed, OrderStatus.Shipped); break;
                case 3: await Steps(orders, id, userId, OrderStatus.Confirmed, OrderStatus.Shipped, OrderStatus.Delivered); break;
                case 4:
                    await Steps(orders, id, userId, OrderStatus.Confirmed, OrderStatus.Shipped, OrderStatus.Delivered);
                    await orders.MarkCashCollectedAsync(id, userId, default); break;
                case 5: await orders.TransitionAsync(id, OrderStatus.Cancelled, userId, "Customer did not answer the confirmation call", default); break;
                case 6: await Steps(orders, id, userId, OrderStatus.Confirmed, OrderStatus.Shipped, OrderStatus.DeliveryFailed); break;
            }
            // Spread the orders over the last two weeks so the dashboard chart has a shape.
            var daysAgo = 13 - j * 13 / Math.Max(1, orderIds.Count - 1);
            var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            await db.Orders.Where(o => o.OrderId == id).ExecuteUpdateAsync(s => s.SetProperty(o => o.CreatedAtUtc, now.AddDays(-daysAgo)));
        }
        Console.WriteLine($"{shop.Slug}: {shop.Items.Length} products, {variantIds.Count} variants, {orderIds.Count} orders.");
    }

    private static async Task Steps(OrderService orders, Guid id, Guid userId, params OrderStatus[] steps)
    {
        foreach (var step in steps) await orders.TransitionAsync(id, step, userId, null, default);
    }
}
