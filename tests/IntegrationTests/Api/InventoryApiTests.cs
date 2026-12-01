using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Platform.BuildingBlocks.TenantContext;
using Platform.Modules.Identity.Application;
using Platform.Modules.Inventory.Application;

namespace IntegrationTests.Api;

[Collection("api")]
public class InventoryApiTests(ApiFixture api)
{
    private static Guid VariantOf(JsonElement product) => product.GetProperty("variants")[0].GetProperty("variantId").GetGuid();

    private static Task<HttpResponseMessage> Adjust(Merchant m, Guid variantId, int delta, string reason = "receive") =>
        m.Http.PostAsJsonAsync($"/api/v1/merchant/variants/{variantId}/stock/adjust", new { delta, reason, note = "test" });

    private static async Task<JsonElement> Stock(Merchant m, Guid variantId) =>
        await (await m.Http.GetAsync($"/api/v1/merchant/variants/{variantId}/stock")).Json();

    /// <summary>Runs the service the way a background worker would: tenant set by trusted code, own scope and connection.</summary>
    private async Task<T> Inv<T>(Guid tenantId, Func<InventoryService, Task<T>> action)
    {
        using var scope = api.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<ITenantContextSetter>().Set(tenantId, TenantResolutionSource.TrustedBackgroundJob);
        return await action(scope.ServiceProvider.GetRequiredService<InventoryService>());
    }

    private async Task<(Merchant Shop, Guid VariantId)> ShopWithStockAsync(int onHand)
    {
        var m = await api.NewMerchantAsync();
        var v = VariantOf(await m.CreateProductAsync("p" + Guid.NewGuid().ToString("N")[..8], ("SKU-" + Guid.NewGuid().ToString("N")[..8], 10000)));
        if (onHand > 0) Assert.Equal(HttpStatusCode.OK, (await Adjust(m, v, onHand)).StatusCode);
        return (m, v);
    }

    [Fact]
    public async Task Adjusting_stock_updates_levels_and_writes_an_audit_trail()
    {
        var (m, v) = await ShopWithStockAsync(10);
        Assert.Equal(HttpStatusCode.OK, (await Adjust(m, v, -3, "damage")).StatusCode);

        var s = await Stock(m, v);
        Assert.Equal(7, s.GetProperty("onHand").GetInt32());
        Assert.Equal(7, s.GetProperty("available").GetInt32());

        var moves = (await (await m.Http.GetAsync($"/api/v1/merchant/variants/{v}/stock/movements")).Json()).EnumerateArray().ToList();
        Assert.Equal(2, moves.Count);
        Assert.Equal(-3, moves[0].GetProperty("delta").GetInt32()); // newest first
        Assert.Equal("Damage", moves[0].GetProperty("reason").GetString());
        Assert.Equal(10, moves[1].GetProperty("delta").GetInt32());
    }

    [Fact]
    public async Task Parallel_shoppers_can_never_reserve_more_than_is_in_stock()
    {
        var (m, v) = await ShopWithStockAsync(3);

        var results = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ =>
            Inv(m.TenantId, s => s.ReserveAsync(v, 1, TimeSpan.FromMinutes(10), CancellationToken.None))));

        Assert.Equal(3, results.Count(r => r is not null)); // exactly the units that exist, however the race plays out
        var s = await Stock(m, v);
        Assert.Equal(3, s.GetProperty("onHand").GetInt32());
        Assert.Equal(3, s.GetProperty("reserved").GetInt32());
        Assert.Equal(0, s.GetProperty("available").GetInt32());
    }

    [Fact]
    public async Task Committing_a_reservation_sells_the_stock_exactly_once()
    {
        var (m, v) = await ShopWithStockAsync(5);
        var reservation = (await Inv(m.TenantId, s => s.ReserveAsync(v, 2, TimeSpan.FromMinutes(10), default)))!.Value;
        var orderId = Guid.NewGuid();

        Assert.True(await Inv(m.TenantId, s => s.CommitAsync(reservation, orderId, default)));
        Assert.False(await Inv(m.TenantId, s => s.CommitAsync(reservation, orderId, default))); // replay changes nothing

        var st = await Stock(m, v);
        Assert.Equal(3, st.GetProperty("onHand").GetInt32());
        Assert.Equal(0, st.GetProperty("reserved").GetInt32());
        var sale = (await (await m.Http.GetAsync($"/api/v1/merchant/variants/{v}/stock/movements")).Json()).EnumerateArray().First();
        Assert.Equal("Sale", sale.GetProperty("reason").GetString());
        Assert.Equal(-2, sale.GetProperty("delta").GetInt32());
        Assert.Equal(orderId.ToString(), sale.GetProperty("reference").GetString());
    }

    [Fact]
    public async Task Released_and_expired_reservations_give_the_stock_back()
    {
        var (m, v) = await ShopWithStockAsync(5);

        var first = (await Inv(m.TenantId, s => s.ReserveAsync(v, 5, TimeSpan.FromMinutes(10), default)))!.Value;
        Assert.Null(await Inv(m.TenantId, s => s.ReserveAsync(v, 1, TimeSpan.FromMinutes(10), default))); // nothing left
        Assert.True(await Inv(m.TenantId, s => s.ReleaseAsync(first, default)));
        Assert.False(await Inv(m.TenantId, s => s.ReleaseAsync(first, default)));
        Assert.Equal(5, (await Stock(m, v)).GetProperty("available").GetInt32());

        // A reservation that is never completed frees itself.
        Assert.NotNull(await Inv(m.TenantId, s => s.ReserveAsync(v, 5, TimeSpan.FromMilliseconds(1), default)));
        await Task.Delay(150);
        Assert.NotNull(await Inv(m.TenantId, s => s.ReserveAsync(v, 5, TimeSpan.FromMinutes(10), default)));
    }

    [Fact]
    public async Task Stock_cannot_be_removed_below_what_shoppers_have_reserved()
    {
        var (m, v) = await ShopWithStockAsync(5);
        await Inv(m.TenantId, s => s.ReserveAsync(v, 3, TimeSpan.FromMinutes(10), default));

        Assert.Equal(HttpStatusCode.Conflict, (await Adjust(m, v, -3, "correction")).StatusCode); // would leave 2 on hand, 3 promised
        Assert.Equal(HttpStatusCode.OK, (await Adjust(m, v, -2, "correction")).StatusCode);
    }

    [Fact]
    public async Task Stock_is_invisible_and_untouchable_across_tenants()
    {
        var (a, v) = await ShopWithStockAsync(4);
        var b = await api.NewMerchantAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await b.Http.GetAsync($"/api/v1/merchant/variants/{v}/stock")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Adjust(b, v, 100)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.Http.GetAsync($"/api/v1/merchant/variants/{v}/stock/movements")).StatusCode);
        Assert.Empty((await (await b.Http.GetAsync("/api/v1/merchant/inventory")).Json()).GetProperty("items").EnumerateArray());

        // A service running for tenant B cannot reserve tenant A's stock either.
        Assert.Null(await Inv(b.TenantId, s => s.ReserveAsync(v, 1, TimeSpan.FromMinutes(10), default)));
        Assert.Equal(4, (await Stock(a, v)).GetProperty("available").GetInt32());
    }

    [Fact]
    public async Task Bad_requests_and_missing_permissions_are_rejected()
    {
        var (m, v) = await ShopWithStockAsync(1);
        Assert.Equal(HttpStatusCode.BadRequest, (await Adjust(m, v, 0)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Adjust(m, v, 5, "sale")).StatusCode); // sales come from orders only
        Assert.Equal(HttpStatusCode.BadRequest, (await Adjust(m, v, 5, "nonsense")).StatusCode);

        var staff = await api.NewUserAsync();
        await api.AddMembershipAsync(m.TenantId, staff.UserId, Roles.Marketing);
        var http = api.ClientFor(staff, m.TenantId);
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync($"/api/v1/merchant/variants/{v}/stock")).StatusCode); // can read
        Assert.Equal(HttpStatusCode.Forbidden,
            (await http.PostAsJsonAsync($"/api/v1/merchant/variants/{v}/stock/adjust", new { delta = 5, reason = "receive" })).StatusCode);
    }

    [Fact]
    public async Task Variants_with_stock_history_cannot_be_deleted_and_the_storefront_shows_availability()
    {
        var m = await api.NewMerchantAsync();
        var p = await m.CreateProductAsync("tracked", ("TR-1", 5000), ("TR-2", 5000));
        var variants = p.GetProperty("variants").EnumerateArray().Select(x => x.GetProperty("variantId").GetGuid()).ToList();
        var pid = p.GetProperty("productId").GetString();
        await m.Http.PostAsync($"/api/v1/merchant/products/{pid}/publish", null);
        await Adjust(m, variants[0], 4);

        var shop = api.Storefront(m.Slug);
        var detail = await (await shop.GetAsync("/api/v1/storefront/products/tracked")).Json();
        var flags = detail.GetProperty("variants").EnumerateArray()
            .ToDictionary(x => x.GetProperty("variantId").GetGuid(), x => x.GetProperty("inStock").GetBoolean());
        Assert.True(flags[variants[0]]);
        Assert.False(flags[variants[1]]);

        Assert.Equal(HttpStatusCode.Conflict, (await m.Http.DeleteAsync($"/api/v1/merchant/products/{pid}/variants/{variants[0]}")).StatusCode);
    }
}
