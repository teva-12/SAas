using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Platform.Infrastructure.Persistence;
using Platform.Modules.Tenancy.Domain;

namespace IntegrationTests.Api;

[Collection("api")]
public class HardeningTests(ApiFixture api)
{
    private static string Ask(string domain, string key = ApiFixture.TlsKey) =>
        $"/internal/tls-allowed?key={Uri.EscapeDataString(key)}&domain={Uri.EscapeDataString(domain)}";

    private async Task AddDomainAsync(Guid tenantId, string domain, TenantDomainStatus status)
    {
        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        db.TenantDomains.Add(new TenantDomain
        {
            TenantDomainId = Guid.NewGuid(), TenantId = tenantId, Domain = domain, Status = status,
            VerificationToken = "token", CreatedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Health_probes_answer_and_every_response_carries_a_request_id()
    {
        var http = api.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/health/live")).StatusCode);
        var ready = await http.GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.OK, ready.StatusCode); // reached the real database
        Assert.True(ready.Headers.Contains("X-Request-Id"));
        Assert.Equal("nosniff", ready.Headers.GetValues("X-Content-Type-Options").Single());

        var req = new HttpRequestMessage(HttpMethod.Get, "/health/live");
        req.Headers.Add("X-Request-Id", "trace-me-123");
        Assert.Equal("trace-me-123", (await http.SendAsync(req)).Headers.GetValues("X-Request-Id").Single());
    }

    [Fact]
    public async Task Api_responses_are_not_cacheable_by_default()
    {
        var m = await api.NewMerchantAsync();
        var res = await api.Storefront(m.Slug).GetAsync("/api/v1/storefront/store");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Contains("no-store", res.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task The_certificate_ask_endpoint_needs_the_shared_key()
    {
        var http = api.CreateClient();
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync(Ask(ApiFixture.RootDomain, key: "wrong"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync($"/internal/tls-allowed?domain={ApiFixture.RootDomain}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync(Ask(ApiFixture.RootDomain))).StatusCode);
    }

    [Fact]
    public async Task Certificates_are_only_issued_for_hostnames_that_belong_to_a_live_store()
    {
        var m = await api.NewMerchantAsync();
        var http = api.CreateClient();

        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync(Ask($"{m.Slug}.{ApiFixture.RootDomain}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync(Ask($"nope-{Guid.NewGuid():N}.{ApiFixture.RootDomain}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync(Ask($"a.{m.Slug}.{ApiFixture.RootDomain}"))).StatusCode); // no nested labels
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync(Ask("evil.example.org"))).StatusCode);

        var pending = $"shop-{Guid.NewGuid():N}.example.com";
        await AddDomainAsync(m.TenantId, pending, TenantDomainStatus.Pending);
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync(Ask(pending))).StatusCode); // not verified yet
        var live = $"live-{Guid.NewGuid():N}.example.com";
        await AddDomainAsync(m.TenantId, live, TenantDomainStatus.Active);
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync(Ask(live.ToUpperInvariant()))).StatusCode); // case-insensitive
    }
}
