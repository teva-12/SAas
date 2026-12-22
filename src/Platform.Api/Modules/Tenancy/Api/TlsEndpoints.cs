using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Platform.Infrastructure.Persistence;
using Platform.Modules.Tenancy.Domain;
using Platform.Modules.Tenancy.Infrastructure;

namespace Platform.Modules.Tenancy.Api;

public static class TlsEndpoints
{
    /// <summary>
    /// "Ask" endpoint for the reverse proxy's on-demand TLS (ADR 0010). Before requesting a certificate for a
    /// hostname, the proxy calls this; only hostnames that belong to us get a 200. That is what stops strangers from
    /// pointing random domains at the server and burning certificate quota. Internal use: protected by a shared key
    /// and not exposed through the public proxy routes.
    /// </summary>
    public static IEndpointRouteBuilder MapTlsEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/internal/tls-allowed", async (string? key, string? domain, IConfiguration config,
            IOptions<TenancyOptions> options, PlatformDbContext db, CancellationToken ct) =>
        {
            var expected = config["Tls:AskKey"];
            if (string.IsNullOrEmpty(expected) || string.IsNullOrEmpty(key)
                || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes(expected)))
                return Results.NotFound();

            var host = (domain ?? "").Trim().TrimEnd('.').ToLowerInvariant();
            if (host.Length is 0 or > 253) return Results.NotFound();

            var root = options.Value.RootDomain.ToLowerInvariant();
            if (host == root) return Results.Ok();

            if (host.EndsWith("." + root, StringComparison.Ordinal))
            {
                var slug = host[..^(root.Length + 1)];
                return slug.Length > 0 && !slug.Contains('.') && await db.Tenants.AnyAsync(t => t.Slug == slug && t.Status == TenantStatus.Active, ct)
                    ? Results.Ok() : Results.NotFound();
            }

            return await db.TenantDomains.AnyAsync(d => d.Domain == host && d.Status == TenantDomainStatus.Active && d.Tenant.Status == TenantStatus.Active, ct)
                ? Results.Ok() : Results.NotFound();
        }).ExcludeFromDescription();
        return app;
    }
}
