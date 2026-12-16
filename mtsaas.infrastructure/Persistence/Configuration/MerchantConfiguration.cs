using Core.Entities.Merchant;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configuration
{
    public class CategoryConfiguration : IEntityTypeConfiguration<Category>
    {
        public void Configure(EntityTypeBuilder<Category> builder)
        {
            builder.HasIndex(c => c.TenantId);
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
