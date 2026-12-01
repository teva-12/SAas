using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Platform.Modules.Identity.Application;

namespace IntegrationTests.Api;

[Collection("api")]
public class CatalogApiTests(ApiFixture api)
{
    private static string Id(JsonElement e) => e.GetProperty("productId").GetString()!;

    [Fact]
    public async Task Created_product_returns_variants_priced_in_the_stores_currency()
    {
        var m = await api.NewMerchantAsync();
        var p = await m.CreateProductAsync("linen-shirt", ("LS-M", 145000), ("LS-L", 145000));
        var variants = p.GetProperty("variants").EnumerateArray().ToList();
        Assert.Equal(2, variants.Count);
        Assert.All(variants, v => Assert.Equal("EGP", v.GetProperty("currencyCode").GetString()));
        Assert.Equal("Draft", p.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Another_tenants_product_does_not_exist_for_me()
    {
        var a = await api.NewMerchantAsync();
        var b = await api.NewMerchantAsync();
        var id = Id(await a.CreateProductAsync("secret-coat", ("SC-1", 100000)));

        Assert.Equal(HttpStatusCode.NotFound, (await b.Http.GetAsync($"/api/v1/merchant/products/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.Http.PutAsJsonAsync($"/api/v1/merchant/products/{id}", new { name = "Hacked" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.Http.PostAsync($"/api/v1/merchant/products/{id}/publish", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.Http.PostAsJsonAsync($"/api/v1/merchant/products/{id}/variants",
            new { sku = "EVIL-1", priceMinor = 1 })).StatusCode);

        var list = await (await b.Http.GetAsync("/api/v1/merchant/products")).Json();
        Assert.Empty(list.GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task Using_someone_elses_tenant_header_is_forbidden()
    {
        var a = await api.NewMerchantAsync();
        var intruder = await api.NewUserAsync();
        var res = await api.ClientFor(intruder, a.TenantId).GetAsync("/api/v1/merchant/products");
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }

    [Fact]
    public async Task Slugs_and_skus_are_unique_per_tenant_not_globally()
    {
        var a = await api.NewMerchantAsync();
        var b = await api.NewMerchantAsync();
        await a.CreateProductAsync("same-slug", ("SAME-SKU", 1000));
        await b.CreateProductAsync("same-slug", ("SAME-SKU", 1000)); // different tenant: allowed

        var dup = await a.Http.PostAsJsonAsync("/api/v1/merchant/products", new { name = "Dup", slug = "same-slug" });
        Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);
        var dupSku = await a.Http.PostAsJsonAsync("/api/v1/merchant/products",
            new { name = "Other", slug = "other", variants = new[] { new { sku = "SAME-SKU", priceMinor = 1000 } } });
        Assert.Equal(HttpStatusCode.Conflict, dupSku.StatusCode);
    }

    [Fact]
    public async Task Invalid_input_is_rejected_with_validation_details()
    {
        var m = await api.NewMerchantAsync();
        var res = await m.Http.PostAsJsonAsync("/api/v1/merchant/products", new
        {
            name = "", slug = "Bad Slug!", variants = new[] { new { sku = "ok-1", priceMinor = 0 } }
        });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        var errors = (await res.Json()).GetProperty("errors");
        Assert.True(errors.TryGetProperty("name", out _));
        Assert.True(errors.TryGetProperty("slug", out _));
        Assert.True(errors.TryGetProperty("variants[0].priceMinor", out _));
    }

    [Fact]
    public async Task Publishing_needs_a_variant_and_the_storefront_only_shows_published_products()
    {
        var m = await api.NewMerchantAsync();
        var shop = api.Storefront(m.Slug);
        var empty = Id(await m.CreateProductAsync("no-variants"));
        var ready = Id(await m.CreateProductAsync("ready-tee", ("RT-1", 69000)));

        Assert.Equal(HttpStatusCode.Conflict, (await m.Http.PostAsync($"/api/v1/merchant/products/{empty}/publish", null)).StatusCode);

        // Drafts are invisible to shoppers.
        Assert.Empty((await (await shop.GetAsync("/api/v1/storefront/products")).Json()).GetProperty("items").EnumerateArray());
        Assert.Equal(HttpStatusCode.NotFound, (await shop.GetAsync("/api/v1/storefront/products/ready-tee")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await m.Http.PostAsync($"/api/v1/merchant/products/{ready}/publish", null)).StatusCode);

        var items = (await (await shop.GetAsync("/api/v1/storefront/products")).Json()).GetProperty("items").EnumerateArray().ToList();
        Assert.Single(items);
        Assert.Equal(69000, items[0].GetProperty("priceFromMinor").GetInt64());
        Assert.Equal(HttpStatusCode.OK, (await shop.GetAsync("/api/v1/storefront/products/ready-tee")).StatusCode);

        // Archiving takes it off the shelf again.
        await m.Http.PostAsync($"/api/v1/merchant/products/{ready}/archive", null);
        Assert.Equal(HttpStatusCode.NotFound, (await shop.GetAsync("/api/v1/storefront/products/ready-tee")).StatusCode);
    }

    [Fact]
    public async Task Storefront_shows_only_the_hosts_own_store_and_hides_unknown_hosts()
    {
        var a = await api.NewMerchantAsync();
        var b = await api.NewMerchantAsync();
        var pa = Id(await a.CreateProductAsync("only-in-a", ("A-1", 1000)));
        await a.Http.PostAsync($"/api/v1/merchant/products/{pa}/publish", null);

        Assert.Equal(HttpStatusCode.OK, (await api.Storefront(a.Slug).GetAsync("/api/v1/storefront/products/only-in-a")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.Storefront(b.Slug).GetAsync("/api/v1/storefront/products/only-in-a")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.Storefront("no-such-store-xyz").GetAsync("/api/v1/storefront/products")).StatusCode);
    }

    [Fact]
    public async Task The_last_active_variant_of_a_published_product_cannot_be_removed()
    {
        var m = await api.NewMerchantAsync();
        var p = await m.CreateProductAsync("one-variant", ("OV-1", 5000));
        var id = Id(p);
        var variantId = p.GetProperty("variants")[0].GetProperty("variantId").GetString();
        await m.Http.PostAsync($"/api/v1/merchant/products/{id}/publish", null);
        Assert.Equal(HttpStatusCode.Conflict, (await m.Http.DeleteAsync($"/api/v1/merchant/products/{id}/variants/{variantId}")).StatusCode);
    }

    [Fact]
    public async Task Keyset_pagination_walks_every_product_exactly_once()
    {
        var m = await api.NewMerchantAsync();
        for (var i = 0; i < 5; i++) await m.CreateProductAsync($"page-{i}", ($"PG-{i}", 1000));

        var seen = new List<string>();
        string? cursor = null;
        do
        {
            var url = "/api/v1/merchant/products?limit=2" + (cursor is null ? "" : "&cursor=" + Uri.EscapeDataString(cursor));
            var page = await (await m.Http.GetAsync(url)).Json();
            seen.AddRange(page.GetProperty("items").EnumerateArray().Select(x => x.GetProperty("slug").GetString()!));
            var next = page.GetProperty("nextCursor");
            cursor = next.ValueKind == JsonValueKind.Null ? null : next.GetString();
        } while (cursor is not null);

        Assert.Equal(5, seen.Count);
        Assert.Equal(5, seen.Distinct().Count());
        Assert.Equal(HttpStatusCode.BadRequest, (await m.Http.GetAsync("/api/v1/merchant/products?cursor=garbage")).StatusCode);
    }

    [Fact]
    public async Task A_marketing_role_can_read_the_catalog_but_not_change_it()
    {
        var owner = await api.NewMerchantAsync();
        var staff = await api.NewUserAsync();
        await api.AddMembershipAsync(owner.TenantId, staff.UserId, Roles.Marketing);
        var http = api.ClientFor(staff, owner.TenantId);

        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/api/v1/merchant/products")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await http.PostAsJsonAsync("/api/v1/merchant/products", new { name = "X", slug = "x" })).StatusCode);
    }

    [Fact]
    public async Task Categories_cannot_be_deleted_while_they_still_hold_products()
    {
        var m = await api.NewMerchantAsync();
        var cat = await (await m.Http.PostAsJsonAsync("/api/v1/merchant/categories", new { name = "Tops", slug = "tops" })).Json();
        var catId = cat.GetProperty("categoryId").GetGuid();
        var res = await m.Http.PostAsJsonAsync("/api/v1/merchant/products", new { name = "Tee", slug = "tee", categoryId = catId });
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await m.Http.DeleteAsync($"/api/v1/merchant/categories/{catId}")).StatusCode);

        var other = await api.NewMerchantAsync();
        var foreign = await other.Http.PostAsJsonAsync("/api/v1/merchant/products", new { name = "Tee", slug = "tee", categoryId = catId });
        Assert.Equal(HttpStatusCode.BadRequest, foreign.StatusCode); // another tenant's category is invisible
    }
}
