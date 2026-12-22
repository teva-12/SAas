using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Platform.BuildingBlocks.TenantContext;
using Platform.Infrastructure.Persistence;
using Platform.Modules.Catalog.Api;
using Platform.Modules.Identity.Api;
using Platform.Modules.Identity.Infrastructure;
using Platform.Modules.Inventory.Api;
using Platform.Modules.Inventory.Application;
using Platform.Modules.Orders.Api;
using Platform.Modules.Orders.Application;
using Platform.Modules.Tenancy.Api;
using Platform.Modules.Tenancy.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<TenancyOptions>(builder.Configuration.GetSection("Tenancy"));
builder.Services.AddScoped<TenantContext>();
builder.Services.AddScoped<ITenantContext>(sp => sp.GetRequiredService<TenantContext>());
builder.Services.AddScoped<ITenantContextSetter>(sp => sp.GetRequiredService<TenantContext>());

builder.Services.AddDbContext<PlatformDbContext>(o =>
    o.UseSqlServer(builder.Configuration.GetConnectionString("Platform")));

builder.Services.AddIdentityModule(builder.Configuration);
builder.Services.AddScoped<InventoryService>();
builder.Services.AddScoped<CheckoutService>();
builder.Services.AddScoped<OrderService>();
builder.Services.AddProblemDetails();

// Auth endpoints: 10 requests/minute per IP (spec 16.1). Behind a reverse proxy, configure
// ForwardedHeaders first so RemoteIpAddress is the real client; also add per-account limits later.
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("auth", http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = builder.Configuration.GetValue("RateLimiting:AuthPermitPerMinute", 10), Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    o.AddPolicy("checkout", http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = builder.Configuration.GetValue("RateLimiting:CheckoutPermitPerMinute", 20), Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});

var app = builder.Build();

// `dotnet run --project src/Platform.Api -- seed-demo` fills the Development database with three fictional stores.
if (args.Contains("seed-demo"))
{
    await Platform.Infrastructure.DemoSeeder.RunAsync(app.Services, app.Environment);
    return;
}

// `... -- migrate` applies pending migrations and exits: the deployment runs it once before starting a new version.
if (args.Contains("migrate"))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<PlatformDbContext>().Database.MigrateAsync();
    Console.WriteLine("Database is up to date.");
    return;
}

// Behind the reverse proxy (Caddy) the real client address arrives in X-Forwarded-For, which rate limiting needs.
// Only switch this on when the API is reachable exclusively through the proxy. The Host header is never rewritten:
// it selects the store.
if (builder.Configuration.GetValue<bool>("Proxy:TrustForwardedHeaders"))
{
    var forwarded = new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto };
    forwarded.KnownNetworks.Clear();
    forwarded.KnownProxies.Clear();
    app.UseForwardedHeaders(forwarded);
}

// Every response carries a request id (also in the logs of that request), plus basic hardening headers.
app.Use(async (ctx, next) =>
{
    var id = ctx.Request.Headers["X-Request-Id"].FirstOrDefault();
    if (string.IsNullOrWhiteSpace(id) || id.Length > 64) id = Guid.NewGuid().ToString("N");
    ctx.Response.Headers["X-Request-Id"] = id;
    ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
    ctx.Response.Headers["Referrer-Policy"] = "no-referrer";
    if (ctx.Request.Path.StartsWithSegments("/api"))
        ctx.Response.OnStarting(() =>
        {
            if (!ctx.Response.Headers.ContainsKey("Cache-Control")) ctx.Response.Headers["Cache-Control"] = "no-store";
            return Task.CompletedTask;
        });
    var log = ctx.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Request");
    using (log.BeginScope(new Dictionary<string, object> { ["RequestId"] = id }))
        await next();
});

app.UseExceptionHandler();
app.UseRateLimiter();
app.UseAuthentication();

// Order matters: tenant + membership must be resolved BEFORE authorization, because permission
// checks depend on the caller's role in the resolved tenant. Path prefixes stand in for separate hosts.
app.UseWhen(c => c.Request.Path.StartsWithSegments("/api/v1/storefront"),
    b => b.UseMiddleware<StorefrontTenantMiddleware>());
app.UseWhen(c => c.Request.Path.StartsWithSegments("/api/v1/merchant"),
    b => b.UseMiddleware<MerchantTenantMiddleware>());

app.UseAuthorization();

app.MapAuthEndpoints();
app.MapTenantEndpoints();
app.MapMerchantEndpoints();
app.MapInventoryEndpoints();
app.MapOrderEndpoints();
app.MapTlsEndpoints();
app.MapStaffEndpoints();

// Probes for the load balancer and uptime monitoring. Live: the process answers. Ready: it can reach its database.
app.MapGet("/health/live", () => Results.Ok(new { status = "ok" }));
app.MapGet("/health/ready", async (PlatformDbContext db, CancellationToken ct) =>
    await db.Database.CanConnectAsync(ct) ? Results.Ok(new { status = "ready" }) : Results.StatusCode(StatusCodes.Status503ServiceUnavailable));
app.MapStorefrontEndpoints();

app.Run();

public partial class Program;
