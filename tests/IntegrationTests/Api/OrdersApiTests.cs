using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Platform.Modules.Identity.Application;

namespace IntegrationTests.Api;

[Collection("api")]
public class OrdersApiTests(ApiFixture api)
{
    private sealed record Shop(Merchant Owner, Guid VariantId, HttpClient Front, string ProductSlug);

    private static object Body(Guid variantId, int qty = 1, string phone = "01012345678") => new
    {
        customer = new { name = "Mona Ahmed", phone, email = "mona@example.com" },
        address = new { governorate = "Cairo", city = "Nasr City", line = "12 Abbas El Akkad St", notes = "Call before arriving" },
        items = new[] { new { variantId, quantity = qty } }
    };

    private static async Task<HttpResponseMessage> Post(HttpClient http, string url, object? body, string? key = null)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, url) { Content = body is null ? null : JsonContent.Create(body) };
        if (key is not null) req.Headers.Add("Idempotency-Key", key);
        return await http.SendAsync(req);
    }

    private async Task<Shop> NewShopAsync(long price = 10000, int stock = 5)
    {
        var m = await api.NewMerchantAsync();
        var slug = "p" + Guid.NewGuid().ToString("N")[..8];
        var product = await m.CreateProductAsync(slug, ("SKU-" + Guid.NewGuid().ToString("N")[..8], price));
        var pid = product.GetProperty("productId").GetString();
        var variant = product.GetProperty("variants")[0].GetProperty("variantId").GetGuid();
        Assert.Equal(HttpStatusCode.NoContent, (await m.Http.PostAsync($"/api/v1/merchant/products/{pid}/publish", null)).StatusCode);
        if (stock > 0)
            Assert.Equal(HttpStatusCode.OK, (await m.Http.PostAsJsonAsync($"/api/v1/merchant/variants/{variant}/stock/adjust", new { delta = stock, reason = "receive" })).StatusCode);
        return new Shop(m, variant, api.Storefront(m.Slug), slug);
    }

    private static async Task<int> Available(Shop s) =>
        (await (await s.Owner.Http.GetAsync($"/api/v1/merchant/variants/{s.VariantId}/stock")).Json()).GetProperty("available").GetInt32();

    [Fact]
    public async Task Checkout_creates_a_cash_on_delivery_order_priced_by_the_server_and_takes_the_stock()
    {
        var s = await NewShopAsync(price: 12000, stock: 5);

        var res = await Post(s.Front, "/api/v1/storefront/checkout", Body(s.VariantId, qty: 2));
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        var order = await res.Json();

        Assert.Equal(1001, order.GetProperty("number").GetInt32());
        Assert.Equal("Placed", order.GetProperty("status").GetString());
        Assert.Equal(24000, order.GetProperty("totalMinor").GetInt64()); // 2 x catalogue price; the client cannot set prices
        Assert.Equal("cashOnDelivery", order.GetProperty("paymentMethod").GetString());
        Assert.Equal(3, await Available(s));

        var second = await (await Post(s.Front, "/api/v1/storefront/checkout", Body(s.VariantId))).Json();
        Assert.Equal(1002, second.GetProperty("number").GetInt32());

        var moves = (await (await s.Owner.Http.GetAsync($"/api/v1/merchant/variants/{s.VariantId}/stock/movements")).Json()).EnumerateArray().ToList();
        Assert.Contains(moves, x => x.GetProperty("reason").GetString() == "Sale" && x.GetProperty("delta").GetInt32() == -2);
    }

    [Fact]
    public async Task The_same_idempotency_key_never_creates_two_orders()
    {
        var s = await NewShopAsync(stock: 5);
        var a = await Post(s.Front, "/api/v1/storefront/checkout", Body(s.VariantId), "key-123");
        var b = await Post(s.Front, "/api/v1/storefront/checkout", Body(s.VariantId), "key-123");

        Assert.Equal(HttpStatusCode.Created, a.StatusCode);
        Assert.Equal(HttpStatusCode.OK, b.StatusCode);
        Assert.Equal((await a.Json()).GetProperty("orderId").GetGuid(), (await b.Json()).GetProperty("orderId").GetGuid());
        Assert.Equal(4, await Available(s)); // taken once
    }

    [Fact]
    public async Task Parallel_checkouts_for_the_last_units_never_oversell()
    {
        var s = await NewShopAsync(stock: 2);

        var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Post(s.Front, "/api/v1/storefront/checkout", Body(s.VariantId))));

        Assert.Equal(2, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(6, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal(0, await Available(s));
        var orders = (await (await s.Owner.Http.GetAsync("/api/v1/merchant/orders")).Json()).GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(2, orders.Count); // the failed attempts left no orders behind
        Assert.Equal(2, orders.Select(o => o.GetProperty("number").GetInt32()).Distinct().Count());
    }

    [Fact]
    public async Task A_partly_available_cart_creates_nothing_and_keeps_the_stock()
    {
        var s = await NewShopAsync(stock: 1);
        var res = await Post(s.Front, "/api/v1/storefront/checkout", Body(s.VariantId, qty: 3));
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        Assert.Equal(1, await Available(s));
        Assert.Empty((await (await s.Owner.Http.GetAsync("/api/v1/merchant/orders")).Json()).GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task Invalid_checkouts_are_rejected_before_anything_is_created()
    {
        var s = await NewShopAsync(stock: 5);
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(s.Front, "/api/v1/storefront/checkout", Body(s.VariantId, phone: "12345"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(s.Front, "/api/v1/storefront/checkout", Body(s.VariantId, qty: 0))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(s.Front, "/api/v1/storefront/checkout", new { customer = new { name = "", phone = "01012345678" }, address = new { }, items = Array.Empty<object>() })).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Post(s.Front, "/api/v1/storefront/checkout", Body(Guid.NewGuid()))).StatusCode);
        Assert.Equal(5, await Available(s));

        // Phone numbers are normalised: +20 and spaces are accepted.
        var ok = await Post(s.Front, "/api/v1/storefront/checkout", Body(s.VariantId, phone: "+20 101 234 5678"));
        Assert.Equal(HttpStatusCode.Created, ok.StatusCode);
    }

    [Fact]
    public async Task Unpublished_products_and_other_stores_variants_cannot_be_bought()
    {
        var a = await NewShopAsync(stock: 5);
        var b = await NewShopAsync(stock: 5);

        // Store B's storefront must not sell store A's variant.
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Post(b.Front, "/api/v1/storefront/checkout", Body(a.VariantId))).StatusCode);
        Assert.Equal(5, await Available(a));

        // Unpublishing takes a product off sale immediately.
        var pid = (await (await a.Owner.Http.GetAsync("/api/v1/merchant/products")).Json()).GetProperty("items")[0].GetProperty("productId").GetString();
        await a.Owner.Http.PostAsync($"/api/v1/merchant/products/{pid}/unpublish", null);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Post(a.Front, "/api/v1/storefront/checkout", Body(a.VariantId))).StatusCode);
    }

    [Fact]
    public async Task Orders_are_invisible_across_tenants()
    {
        var a = await NewShopAsync(stock: 5);
        var b = await api.NewMerchantAsync();
        var order = await (await Post(a.Front, "/api/v1/storefront/checkout", Body(a.VariantId))).Json();
        var id = order.GetProperty("orderId").GetGuid();

        Assert.Equal(HttpStatusCode.NotFound, (await b.Http.GetAsync($"/api/v1/merchant/orders/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.Http.PostAsync($"/api/v1/merchant/orders/{id}/confirm", null)).StatusCode);
        Assert.Empty((await (await b.Http.GetAsync("/api/v1/merchant/orders")).Json()).GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task An_order_moves_through_delivery_with_an_audit_trail_and_a_return_restocks()
    {
        var s = await NewShopAsync(stock: 5);
        var id = (await (await Post(s.Front, "/api/v1/storefront/checkout", Body(s.VariantId, qty: 2))).Json()).GetProperty("orderId").GetGuid();
        string Url(string step) => $"/api/v1/merchant/orders/{id}/{step}";

        Assert.Equal(HttpStatusCode.Conflict, (await s.Owner.Http.PostAsync(Url("ship"), null)).StatusCode); // must confirm first
        foreach (var step in new[] { "confirm", "ship", "deliver", "cash-collected" })
            Assert.Equal(HttpStatusCode.NoContent, (await s.Owner.Http.PostAsync(Url(step), null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await s.Owner.Http.PostAsync(Url("cash-collected"), null)).StatusCode); // only once
        Assert.Equal(HttpStatusCode.Conflict, (await s.Owner.Http.PostAsJsonAsync(Url("cancel"), new { reason = "late" })).StatusCode); // too late

        var detail = await (await s.Owner.Http.GetAsync($"/api/v1/merchant/orders/{id}")).Json();
        Assert.Equal("Delivered", detail.GetProperty("status").GetString());
        Assert.Equal(5, detail.GetProperty("events").GetArrayLength()); // placed, confirmed, shipped, delivered, cash collected
        Assert.Equal(3, await Available(s));

        Assert.Equal(HttpStatusCode.NoContent, (await s.Owner.Http.PostAsync(Url("returned"), null)).StatusCode);
        Assert.Equal(5, await Available(s)); // the 2 units are back
    }

    [Fact]
    public async Task Cancelling_requires_a_reason_and_gives_the_stock_back_once()
    {
        var s = await NewShopAsync(stock: 5);
        var id = (await (await Post(s.Front, "/api/v1/storefront/checkout", Body(s.VariantId, qty: 3))).Json()).GetProperty("orderId").GetGuid();
        Assert.Equal(2, await Available(s));

        Assert.Equal(HttpStatusCode.BadRequest, (await s.Owner.Http.PostAsJsonAsync($"/api/v1/merchant/orders/{id}/cancel", new { reason = "" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await s.Owner.Http.PostAsJsonAsync($"/api/v1/merchant/orders/{id}/cancel", new { reason = "Customer did not answer" })).StatusCode);
        Assert.Equal(5, await Available(s));
        Assert.Equal(HttpStatusCode.Conflict, (await s.Owner.Http.PostAsJsonAsync($"/api/v1/merchant/orders/{id}/cancel", new { reason = "again" })).StatusCode);
        Assert.Equal(5, await Available(s)); // not restocked twice
    }

    [Fact]
    public async Task Shipping_settings_change_the_quote_and_free_shipping_applies_over_the_threshold()
    {
        var s = await NewShopAsync(price: 10000, stock: 20);
        Assert.Equal(HttpStatusCode.OK, (await s.Owner.Http.PutAsJsonAsync("/api/v1/merchant/settings", new { shippingFeeMinor = 5000, freeShippingOverMinor = 30000 })).StatusCode);

        var small = await (await Post(s.Front, "/api/v1/storefront/cart/quote", new { items = new[] { new { variantId = s.VariantId, quantity = 1 } } })).Json();
        Assert.Equal(10000, small.GetProperty("subtotalMinor").GetInt64());
        Assert.Equal(5000, small.GetProperty("shippingMinor").GetInt64());
        Assert.Equal(15000, small.GetProperty("totalMinor").GetInt64());

        var big = await (await Post(s.Front, "/api/v1/storefront/cart/quote", new { items = new[] { new { variantId = s.VariantId, quantity = 3 } } })).Json();
        Assert.Equal(0, big.GetProperty("shippingMinor").GetInt64());

        var order = await (await Post(s.Front, "/api/v1/storefront/checkout", Body(s.VariantId))).Json();
        Assert.Equal(15000, order.GetProperty("totalMinor").GetInt64());
    }

    [Fact]
    public async Task Roles_control_who_can_see_and_manage_orders_and_settings()
    {
        var s = await NewShopAsync(stock: 5);
        var id = (await (await Post(s.Front, "/api/v1/storefront/checkout", Body(s.VariantId))).Json()).GetProperty("orderId").GetGuid();

        var marketing = await api.NewUserAsync();
        await api.AddMembershipAsync(s.Owner.TenantId, marketing.UserId, Roles.Marketing);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.ClientFor(marketing, s.Owner.TenantId).GetAsync("/api/v1/merchant/orders")).StatusCode);

        var support = await api.NewUserAsync();
        await api.AddMembershipAsync(s.Owner.TenantId, support.UserId, Roles.SupportAgent);
        var http = api.ClientFor(support, s.Owner.TenantId);
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/api/v1/merchant/orders")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await http.PostAsync($"/api/v1/merchant/orders/{id}/confirm", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await http.PutAsJsonAsync("/api/v1/merchant/settings", new { shippingFeeMinor = 1 })).StatusCode);
    }
}
