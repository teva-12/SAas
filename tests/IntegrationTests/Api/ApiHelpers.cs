using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Platform.Infrastructure.Persistence;
using Platform.Modules.Tenancy.Domain;

namespace IntegrationTests.Api;

public sealed record TestUser(string Email, string Token, Guid UserId);
public sealed record Merchant(HttpClient Http, Guid TenantId, string Slug, TestUser User);

public static class ApiHelpers
{
    private const string Password = "a-long-password-1";

    public static async Task<JsonElement> Json(this HttpResponseMessage r) => await r.Content.ReadFromJsonAsync<JsonElement>();

    public static async Task<TestUser> NewUserAsync(this ApiFixture api)
    {
        var email = $"u{Guid.NewGuid():N}@example.com";
        var http = api.CreateClient();
        var reg = await http.PostAsJsonAsync("/api/v1/auth/register", new { email, password = Password });
        reg.EnsureSuccessStatusCode();
        var userId = (await reg.Json()).GetProperty("userId").GetGuid();
        var login = await http.PostAsJsonAsync("/api/v1/auth/login", new { email, password = Password });
        login.EnsureSuccessStatusCode();
        return new TestUser(email, (await login.Json()).GetProperty("accessToken").GetString()!, userId);
    }

    public static HttpClient ClientFor(this ApiFixture api, TestUser user, Guid? tenantId = null)
    {
        var http = api.CreateClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", user.Token);
        if (tenantId is { } t) http.DefaultRequestHeaders.Add("X-Tenant-Id", t.ToString());
        return http;
    }

    /// <summary>A fresh user who owns a fresh store, with a client already carrying their token and tenant header.</summary>
    public static async Task<Merchant> NewMerchantAsync(this ApiFixture api)
    {
        var user = await api.NewUserAsync();
        var slug = "t" + Guid.NewGuid().ToString("N")[..12];
        var res = await api.ClientFor(user).PostAsJsonAsync("/api/v1/tenants",
            new { name = "Test store " + slug, slug, locale = "en", timeZoneId = "Africa/Cairo", currencyCode = "EGP" });
        res.EnsureSuccessStatusCode();
        var tenantId = (await res.Json()).GetProperty("tenantId").GetGuid();
        return new Merchant(api.ClientFor(user, tenantId), tenantId, slug, user);
    }

    /// <summary>Anonymous shopper client for a store: the tenant is chosen purely by the Host header.</summary>
    public static HttpClient Storefront(this ApiFixture api, string slug)
    {
        var http = api.CreateClient();
        http.DefaultRequestHeaders.Host = $"{slug}.{ApiFixture.RootDomain}";
        return http;
    }

    public static async Task<JsonElement> CreateProductAsync(this Merchant m, string slug, params (string Sku, long Price)[] variants)
    {
        var res = await m.Http.PostAsJsonAsync("/api/v1/merchant/products", new
        {
            name = "Product " + slug, slug,
            variants = variants.Select(v => new { sku = v.Sku, size = "M", color = "Sand", priceMinor = v.Price }).ToArray()
        });
        Assert.Equal(System.Net.HttpStatusCode.Created, res.StatusCode);
        return await res.Json();
    }

    public static async Task AddMembershipAsync(this ApiFixture api, Guid tenantId, Guid userId, string role)
    {
        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        db.TenantMemberships.Add(new TenantMembership
        {
            TenantMembershipId = Guid.NewGuid(), TenantId = tenantId, UserId = userId, RoleCode = role,
            Status = MembershipStatus.Active, CreatedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
    }
}
