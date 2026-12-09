using HealthPractiseSupportOffice.Domain.Products;
using HealthPractiseSupportOffice.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace HealthPractiseSupportOffice.IntegrationTests;

public sealed class SqlServerFactAttribute : FactAttribute
{
    public SqlServerFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("SQLSERVER_TEST_CONNECTION_STRING")))
            Skip = "Set SQLSERVER_TEST_CONNECTION_STRING to a dedicated disposable SQL Server database to run this test.";
    }
}

public sealed class SqlServerConstraintTests
{
    [SqlServerFact]
    public async Task Migration_enforces_unique_sku_in_sql_server()
    {
        var connectionString = Environment.GetEnvironmentVariable("SQLSERVER_TEST_CONNECTION_STRING")!;
        var options = new DbContextOptionsBuilder<ProductDbContext>().UseSqlServer(connectionString).Options;
        var sku = $"SQLTEST-{Guid.NewGuid():N}";

        await using var db = new ProductDbContext(options);
        await db.Database.MigrateAsync();
        var now = DateTimeOffset.UtcNow;
        db.Products.Add(new Product { Id = Guid.NewGuid(), Sku = sku, Name = "First", Price = 1m, CreatedAtUtc = now, UpdatedAtUtc = now });
        await db.SaveChangesAsync();

        try
        {
            db.Products.Add(new Product { Id = Guid.NewGuid(), Sku = sku, Name = "Duplicate", Price = 2m, CreatedAtUtc = now, UpdatedAtUtc = now });
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }
        finally
        {
            db.ChangeTracker.Clear();
            await db.Products.Where(product => product.Sku == sku).ExecuteDeleteAsync();
        }
    }
}
