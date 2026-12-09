using HealthPractiseSupportOffice.Domain.Products;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

#nullable disable

namespace HealthPractiseSupportOffice.Infrastructure.Migrations;

[DbContext(typeof(ProductDbContext))]
public sealed class ProductDbContextModelSnapshot : ModelSnapshot
{
    protected override void BuildModel(ModelBuilder modelBuilder)
    {
        modelBuilder.HasAnnotation("ProductVersion", "10.0.16");

        modelBuilder.Entity<Product>(entity =>
        {
            entity.ToTable("Products");
            entity.HasKey(product => product.Id);
            entity.Property(product => product.Sku).IsRequired().HasMaxLength(64);
            entity.Property(product => product.Name).IsRequired().HasMaxLength(200);
            entity.Property(product => product.Description).HasMaxLength(2000);
            entity.Property(product => product.Price).HasPrecision(18, 2);
            entity.Property(product => product.CreatedAtUtc).IsRequired();
            entity.Property(product => product.UpdatedAtUtc).IsRequired();
            entity.HasIndex(product => new { product.Name, product.Id }).HasDatabaseName("IX_Products_Name_Id");
            entity.HasIndex(product => product.Sku).IsUnique().HasDatabaseName("UX_Products_Sku");
        });
    }
}
