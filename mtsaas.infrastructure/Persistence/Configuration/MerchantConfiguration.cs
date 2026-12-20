using Core.Entities.Merchant;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Text.Json;

namespace Infrastructure.Persistence.Configuration
{
    public class CategoryConfiguration : IEntityTypeConfiguration<Category>
    {
        public void Configure(EntityTypeBuilder<Category> builder)
        {
            builder.HasIndex(c => c.TenantId);
            // A main category cannot be removed while it has sub categories
            builder.HasOne(c => c.Parent)
                .WithMany(c => c.Children)
                .HasForeignKey(c => c.ParentId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }

    public class ProductConfiguration : IEntityTypeConfiguration<Product>
    {
        public void Configure(EntityTypeBuilder<Product> builder)
        {
            builder.HasIndex(p => p.TenantId);

            // A category that has products cannot be deleted.
            builder.HasOne(p => p.Category)
                .WithMany()
                .HasForeignKey(p => p.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasIndex(p => new { p.TenantId, p.Sku }).IsUnique().HasFilter("sku IS NOT NULL");

            builder.HasMany(p => p.PriceTiers)
                .WithOne(t => t.Product)
                .HasForeignKey(t => t.ProductId)
                .OnDelete(DeleteBehavior.Cascade);

            // The images belong to the product: removing one from the list deletes its row.
            builder.HasMany(p => p.Images)
                .WithOne(i => i.Product)
                .HasForeignKey(i => i.ProductId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasMany(p => p.Variants)
                .WithOne(v => v.Product)
                .HasForeignKey(v => v.ProductId)
                .OnDelete(DeleteBehavior.Cascade);

            // The options are a small list read and written with the product: one jsonb column.
            builder.Property(p => p.Options)
                .HasColumnType("jsonb")
                .HasConversion(
                    options => JsonSerializer.Serialize(options, OptionsJson),
                    json => JsonSerializer.Deserialize<List<ProductOption>>(json, OptionsJson) ?? new List<ProductOption>())
                .Metadata.SetValueComparer(new ValueComparer<List<ProductOption>>(
                    (left, right) => JsonSerializer.Serialize(left, OptionsJson) == JsonSerializer.Serialize(right, OptionsJson),
                    options => JsonSerializer.Serialize(options, OptionsJson).GetHashCode(),
                    options => JsonSerializer.Deserialize<List<ProductOption>>(JsonSerializer.Serialize(options, OptionsJson), OptionsJson)!));
            builder.Property(p => p.Options).HasDefaultValueSql("'[]'::jsonb");
        }

        private static readonly JsonSerializerOptions OptionsJson = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };
    }

    public class ProductVariantConfiguration : IEntityTypeConfiguration<ProductVariant>
    {
        public void Configure(EntityTypeBuilder<ProductVariant> builder)
        {
            builder.HasIndex(v => new { v.ProductId, v.Value1, v.Value2 }).IsUnique().AreNullsDistinct(false);
            builder.Ignore(v => v.DisplayName);
        }
    }

    public class OrderConfiguration : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
            builder.HasIndex(o => new { o.TenantId, o.OrderNumber }).IsUnique();
            builder.HasIndex(o => new { o.TenantId, o.CreatedAt });

            builder.HasMany(o => o.Lines)
                .WithOne(l => l.Order)
                .HasForeignKey(l => l.OrderId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasMany(o => o.Comments)
                .WithOne()
                .HasForeignKey(comment => comment.OrderId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }

    public class OrderLineConfiguration : IEntityTypeConfiguration<OrderLine>
    {
        public void Configure(EntityTypeBuilder<OrderLine> builder)
        {
            // A product that was ordered cannot be deleted.
            builder.HasOne(l => l.Product)
                .WithMany()
                .HasForeignKey(l => l.ProductId)
                .OnDelete(DeleteBehavior.Restrict);

            // A deleted variant leaves its old order lines with only the copied VariantName.
            builder.HasOne(l => l.Variant)
                .WithMany()
                .HasForeignKey(l => l.VariantId)
                .OnDelete(DeleteBehavior.SetNull);
        }
    }

    public class ShippingConfiguration :
        IEntityTypeConfiguration<ShippingSettings>,
        IEntityTypeConfiguration<ShippingGovernorateFee>,
        IEntityTypeConfiguration<ShippingScheduleEntry>
    {
        public void Configure(EntityTypeBuilder<ShippingSettings> builder)
            => builder.HasIndex(s => s.TenantId).IsUnique();

        public void Configure(EntityTypeBuilder<ShippingGovernorateFee> builder)
            => builder.HasIndex(f => new { f.TenantId, f.Governorate }).IsUnique();

        public void Configure(EntityTypeBuilder<ShippingScheduleEntry> builder)
            => builder.HasIndex(e => new { e.TenantId, e.Weekday, e.Governorate }).IsUnique();
    }

    public class ActivityLogConfiguration : IEntityTypeConfiguration<ActivityLog>
    {
        public void Configure(EntityTypeBuilder<ActivityLog> builder)
        {
            builder.HasIndex(l => new { l.TenantId, l.CreatedAt });
        }
    }

    public class ProductPricingConfiguration :
        IEntityTypeConfiguration<ProductPriceTier>,
        IEntityTypeConfiguration<ProductDailyExpense>
    {
        public void Configure(EntityTypeBuilder<ProductPriceTier> builder)
            => builder.HasIndex(t => new { t.ProductId, t.Quantity }).IsUnique();

        public void Configure(EntityTypeBuilder<ProductDailyExpense> builder)
        {
            builder.HasIndex(e => new { e.TenantId, e.ProductId, e.Date }).IsUnique();
            builder.HasOne(e => e.Product)
                .WithMany()
                .HasForeignKey(e => e.ProductId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
