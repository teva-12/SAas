using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Platform.Infrastructure.Persistence;

namespace IntegrationTests.Api;

/// <summary>
/// Boots the real API in-process against a REAL SQL Server database that is wiped and re-migrated once per run.
/// Set TEST_SQL_CONNECTION to point somewhere else (e.g. a CI service container). The database name MUST contain "Test".
/// </summary>
public sealed class ApiFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string RootDomain = "localtest.me";
    public const string TlsKey = "test-ask-key";

    static ApiFixture()
    {
        var conn = Environment.GetEnvironmentVariable("TEST_SQL_CONNECTION")
                   ?? "Server=.;Database=FashionPlatform_Tests;Trusted_Connection=True;TrustServerCertificate=True";
        // Environment variables outrank appsettings and user-secrets, so tests can never touch your dev database.
        Environment.SetEnvironmentVariable("ConnectionStrings__Platform", conn);
        Environment.SetEnvironmentVariable("Jwt__SigningKey", new string('t', 64));
        Environment.SetEnvironmentVariable("Tenancy__RootDomain", RootDomain);
        Environment.SetEnvironmentVariable("RateLimiting__AuthPermitPerMinute", "100000");
        Environment.SetEnvironmentVariable("RateLimiting__CheckoutPermitPerMinute", "100000");
        Environment.SetEnvironmentVariable("Tls__AskKey", TlsKey);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder) => builder.UseEnvironment("Testing");

    public async Task InitializeAsync()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var name = db.Database.GetDbConnection().Database;
        if (!name.Contains("Test", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Refusing to wipe database '{name}': its name must contain 'Test'.");
        await db.Database.EnsureDeletedAsync();
        await db.Database.MigrateAsync();
    }

    Task IAsyncLifetime.DisposeAsync() => Task.CompletedTask;
}

[CollectionDefinition("api")]
public sealed class ApiCollection : ICollectionFixture<ApiFixture>;
