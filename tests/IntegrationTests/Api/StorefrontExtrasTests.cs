using System.Net;
using System.Net.Http.Json;

namespace IntegrationTests.Api;

[Collection("api")]
public class StorefrontExtrasTests(ApiFixture api)
{
    private static object Checkout(Guid variantId, int qty = 1) => new
    {
        customer = new { name = "Mona Ahmed", phone = "01012345678" },
        address = new { governorate = "Cairo", city = "Nasr City", line = "12 Abbas El Akkad St" },
        items = new[] { new { variantId, quantity = qty } }
    };

    [Fact]
    public async Task Garment_type_is_validated_and_reaches_the_storefront()
    {
        var m = await api.NewMerchantAsync();
        var bad = await m.Http.PostAsJsonAsync("/api/v1/merchant/products", new { name = "Hat", slug = "hat", garmentType = "hat" });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.True((await bad.Json()).GetProperty("errors").TryGetProperty("garmentType", out _));

        var res = await m.Http.PostAsJsonAsync("/api/v1/merchant/products", new
        {
            name = "Maxi", slug = "maxi", garmentType = "dress",
            variants = new[] { new { sku = "MX-1", size = "M", color = "Olive", priceMinor = 250000 } }
        });
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        var id = (await res.Json()).GetProperty("productId").GetString();
        await m.Http.PostAsync($"/api/v1/merchant/products/{id}/publish", null);

        var shop = api.Storefront(m.Slug);
        var detail = await (await shop.GetAsync("/api/v1/storefront/products/maxi")).Json();
        Assert.Equal("dress", detail.GetProperty("garmentType").GetString());
        var item = (await (await shop.GetAsync("/api/v1/storefront/products")).Json()).GetProperty("items")[0];
        Assert.Equal("dress", item.GetProperty("garmentType").GetString());
        Assert.Equal("Olive", item.GetProperty("colors")[0].GetString());
    }

    [Fact]
    public async Task Store_info_describes_the_store_for_the_host_and_hides_unknown_hosts()
    {
        var m = await api.NewMerchantAsync();
        await m.Http.PutAsJsonAsync("/api/v1/merchant/settings", new { shippingFeeMinor = 6000, freeShippingOverMinor = 150000 });

        var store = await (await api.Storefront(m.Slug).GetAsync("/api/v1/storefront/store")).Json();
        Assert.Equal("EGP", store.GetProperty("currencyCode").GetString());
        Assert.Equal(m.Slug, store.GetProperty("slug").GetString());
        Assert.Equal(6000, store.GetProperty("shippingFeeMinor").GetInt64());
        Assert.Equal(HttpStatusCode.NotFound, (await api.Storefront("no-such-store-xyz").GetAsync("/api/v1/storefront/store")).StatusCode);
    }

    [Fact]
    public async Task Dashboard_summarises_orders_sales_and_stock_for_the_store_only()
    {
        var m = await api.NewMerchantAsync();
        var other = await api.NewMerchantAsync();
        var p = await m.CreateProductAsync("dash", ("DS-1", 10000));
        var pid = p.GetProperty("productId").GetString();
        var variant = p.GetProperty("variants")[0].GetProperty("variantId").GetGuid();
        await m.Http.PostAsync($"/api/v1/merchant/products/{pid}/publish", null);
        await m.Http.PostAsJsonAsync($"/api/v1/merchant/variants/{variant}/stock/adjust", new { delta = 10, reason = "receive" });

        var shop = api.Storefront(m.Slug);
        var o1 = (await (await shop.PostAsJsonAsync("/api/v1/storefront/checkout", Checkout(variant, 2))).Json()).GetProperty("orderId").GetGuid();
        await shop.PostAsJsonAsync("/api/v1/storefront/checkout", Checkout(variant, 1));
        await m.Http.PostAsync($"/api/v1/merchant/orders/{o1}/confirm", null);

        var d = await (await m.Http.GetAsync("/api/v1/merchant/dashboard")).Json();
        var byStatus = d.GetProperty("byStatus").EnumerateArray().ToDictionary(x => x.GetProperty("status").GetString()!, x => x.GetProperty("count").GetInt32());
        Assert.Equal(1, byStatus["Placed"]);
        Assert.Equal(1, byStatus["Confirmed"]);
        Assert.Equal(30000, d.GetProperty("salesMinor").GetInt64());
        Assert.Equal(1, d.GetProperty("activeProducts").GetInt32());
        Assert.Equal(2, d.GetProperty("recent").GetArrayLength());

        var empty = await (await other.Http.GetAsync("/api/v1/merchant/dashboard")).Json(); // another store sees nothing of ours
        Assert.Equal(0, empty.GetProperty("salesMinor").GetInt64());
        Assert.Equal(0, empty.GetProperty("recent").GetArrayLength());
    }
}
