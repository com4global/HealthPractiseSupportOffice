using HealthPractiseSupportOffice.Infrastructure;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace HealthPractiseSupportOffice.IntegrationTests;

public sealed class TestApplicationFactory : WebApplicationFactory<Program>
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly int _rateLimit;

    public TestApplicationFactory(int rateLimit = 1000)
    {
        _rateLimit = rateLimit;
        _connection.Open();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Database:ConnectionString"] = "Data Source=integration-tests.db",
                ["Authentication:Oidc:Authority"] = "https://identity.example.test/",
                ["Authentication:Oidc:Audience"] = "starter-api-tests",
                ["Authentication:Oidc:ScopeClaimName"] = "scope",
                ["RateLimit:PermitLimit"] = _rateLimit.ToString(),
                ["RateLimit:WindowSeconds"] = "60"
            }));
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IDbContextOptionsConfiguration<ProductDbContext>>();
            services.RemoveAll<DbContextOptions<ProductDbContext>>();
            services.RemoveAll<ProductDbContext>();
            services.AddDbContext<ProductDbContext>(options => options.UseSqlite(_connection));
            services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = TestAuthenticationHandler.SchemeName;
                options.DefaultChallengeScheme = TestAuthenticationHandler.SchemeName;
                options.DefaultScheme = TestAuthenticationHandler.SchemeName;
            }).AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>(TestAuthenticationHandler.SchemeName, _ => { });
        });
    }

    public HttpClient CreateInitializedClient(string? scopes = null, bool authenticated = true)
    {
        var client = CreateClient();
        using var scope = Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<ProductDbContext>().Database.EnsureCreated();
        if (authenticated)
        {
            client.DefaultRequestHeaders.Add("X-Test-Authenticated", "true");
            if (scopes is not null)
                client.DefaultRequestHeaders.Add("X-Test-Scopes", scopes);
        }
        return client;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
            _connection.Dispose();
    }
}
