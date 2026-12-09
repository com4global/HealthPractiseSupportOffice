using HealthPractiseSupportOffice.Domain.Products;
using Microsoft.EntityFrameworkCore;

namespace HealthPractiseSupportOffice.Infrastructure;

public sealed class ProductDbContext(DbContextOptions<ProductDbContext> options) : DbContext(options)
{
    public DbSet<Product> Products => Set<Product>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var product = modelBuilder.Entity<Product>();
        product.ToTable("Products");
        product.HasKey(item => item.Id);
        product.Property(item => item.Sku).HasMaxLength(64).IsRequired();
        product.Property(item => item.Name).HasMaxLength(200).IsRequired();
        product.Property(item => item.Description).HasMaxLength(2000);
        product.Property(item => item.Price).HasPrecision(18, 2);
        product.Property(item => item.CreatedAtUtc).IsRequired();
        product.Property(item => item.UpdatedAtUtc).IsRequired();
        product.HasIndex(item => item.Sku).IsUnique().HasDatabaseName("UX_Products_Sku");
        product.HasIndex(item => new { item.Name, item.Id }).HasDatabaseName("IX_Products_Name_Id");
    }
}
