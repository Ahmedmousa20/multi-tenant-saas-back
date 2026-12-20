using Core.Constants;
using Core.Entities;
using Core.Entities.Merchant;
using Core.Entities.Platform;
using Core.Exceptions;
using Core.Models.Auth;
using Core.Tenancy;
using Infrastructure.Persistence.Configuration;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using System.Reflection;

namespace Infrastructure.Persistence.Data;

public class ApplicationDBContext : IdentityDbContext<ApplicationUser, ApplicationRole, string>
{
    private static readonly MethodInfo ApplyTenantFilterMethod = typeof(ApplicationDBContext)
        .GetMethod(nameof(ApplyTenantFilter), BindingFlags.Instance | BindingFlags.NonPublic)!;

    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ITenantContext _tenantContext;

    public ApplicationDBContext(
        IHttpContextAccessor httpContextAccessor,
        ITenantContext tenantContext,
        DbContextOptions<ApplicationDBContext> options
    )
        : base(options)
    {
        _httpContextAccessor = httpContextAccessor;
        _tenantContext = tenantContext;
    }

    // Read by the global tenant filter on every query.
    public int? CurrentTenantId => _tenantContext.TenantId;

    #region Platform
    public DbSet<Tenant> Tenants { get; set; }
    #endregion

    #region Merchant
    public DbSet<Category> Categories { get; set; }
    public DbSet<Product> Products { get; set; }
    public DbSet<ProductImage> ProductImages { get; set; }
    public DbSet<ProductVariant> ProductVariants { get; set; }
    public DbSet<Order> Orders { get; set; }
    public DbSet<OrderLine> OrderLines { get; set; }
    public DbSet<ShippingSettings> ShippingSettings { get; set; }
    public DbSet<StoreSettings> StoreSettings { get; set; }
    public DbSet<ShippingGovernorateFee> ShippingGovernorateFees { get; set; }
    public DbSet<ShippingScheduleEntry> ShippingScheduleEntries { get; set; }
    public DbSet<ActivityLog> ActivityLogs { get; set; }
    public DbSet<ProductPriceTier> ProductPriceTiers { get; set; }
    public DbSet<ProductDailyExpense> ProductDailyExpenses { get; set; }
    #endregion

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.ApplyConfiguration(new TenantConfiguration());
        builder.ApplyConfiguration(new ApplicationUserConfiguration());
        builder.ApplyConfiguration(new ApplicationRoleConfiguration());
        builder.ApplyConfiguration(new CategoryConfiguration());
        builder.ApplyConfiguration(new ProductConfiguration());
        builder.ApplyConfiguration(new ProductVariantConfiguration());
        builder.ApplyConfiguration(new OrderConfiguration());
        builder.ApplyConfiguration(new OrderLineConfiguration());
        builder.ApplyConfiguration<ShippingSettings>(new ShippingConfiguration());
        builder.ApplyConfiguration<ShippingGovernorateFee>(new ShippingConfiguration());
        builder.ApplyConfiguration<ShippingScheduleEntry>(new ShippingConfiguration());
        builder.ApplyConfiguration(new ActivityLogConfiguration());
        builder.Entity<StoreSettings>().HasIndex(s => s.TenantId).IsUnique();
        builder.ApplyConfiguration<ProductPriceTier>(new ProductPricingConfiguration());
        builder.ApplyConfiguration<ProductDailyExpense>(new ProductPricingConfiguration());
        builder.Entity<OrderNumberCounter>().HasOne<Tenant>().WithOne()
            .HasForeignKey<OrderNumberCounter>(counter => counter.TenantId)
            .OnDelete(DeleteBehavior.Cascade);

        ConfigureIdentityTableNames(builder);
        ConfigureSharedEntityRules(builder);
    }

    #region Model rules applied once for all entities

    private static void ConfigureIdentityTableNames(ModelBuilder builder)
    {
        builder.Entity<ApplicationUser>().ToTable("users");
        builder.Entity<ApplicationRole>().ToTable("roles");
        builder.Entity<IdentityUserRole<string>>().ToTable("user_roles");
        builder.Entity<IdentityUserClaim<string>>().ToTable("user_claims");
        builder.Entity<IdentityUserLogin<string>>().ToTable("user_logins");
        builder.Entity<IdentityUserToken<string>>().ToTable("user_tokens");
        builder.Entity<IdentityRoleClaim<string>>().ToTable("role_claims");
    }

    private void ConfigureSharedEntityRules(ModelBuilder builder)
    {
        foreach (var entityType in builder.Model.GetEntityTypes().ToList())
        {
            var clrType = entityType.ClrType;

            // Optimistic concurrency on the PostgreSQL system column xmin (no extra column).
            if (typeof(TransactionEntityBase).IsAssignableFrom(clrType))
            {
                builder.Entity(clrType)
                    .Property<uint>(nameof(TransactionEntityBase.RowVersion))
                    .HasColumnName("xmin")
                    .HasColumnType("xid")
                    .IsRowVersion();
            }

            // Tenant isolation: every tenant-owned entity is filtered by the current tenant.
            if (typeof(ITenantEntity).IsAssignableFrom(clrType))
            {
                ApplyTenantFilterMethod.MakeGenericMethod(clrType).Invoke(this, new object[] { builder });

                // tenant_id is a real foreign key: a row cannot point to a tenant that does not exist.
                builder.Entity(clrType)
                    .HasOne(typeof(Tenant))
                    .WithMany()
                    .HasForeignKey(nameof(ITenantEntity.TenantId))
                    .OnDelete(DeleteBehavior.Restrict);
            }
        }
    }

    private void ApplyTenantFilter<TEntity>(ModelBuilder builder)
        where TEntity : class, ITenantEntity
    {
        builder.Entity<TEntity>().HasQueryFilter(e => e.TenantId == CurrentTenantId);
    }

    #endregion

    #region Save

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ApplyAuditAndTenantRules();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        ApplyAuditAndTenantRules();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void ApplyAuditAndTenantRules()
    {
        var userId = _httpContextAccessor
            .HttpContext?.User.Claims.FirstOrDefault(c => c.Type == "uid")
            ?.Value;

        foreach (var entityEntry in ChangeTracker.Entries<TransactionEntityBase>())
        {
            if (entityEntry.State == EntityState.Added)
            {
                entityEntry.Entity.CreatedByUserId = userId;
                entityEntry.Entity.CreatedAt = DateTime.UtcNow;
            }
            else if (entityEntry.State == EntityState.Modified)
            {
                entityEntry.Entity.UpdatedByUserId = userId;
                entityEntry.Entity.UpdatedAt = DateTime.UtcNow;

                // Creation data never changes after insert, whatever the client sends.
                KeepOriginalValue(entityEntry.Property(nameof(TransactionEntityBase.CreatedAt)));
                KeepOriginalValue(entityEntry.Property(nameof(TransactionEntityBase.CreatedByUserId)));
            }
        }

        foreach (var entityEntry in ChangeTracker.Entries<ITenantEntity>())
        {
            if (entityEntry.State == EntityState.Added)
            {
                if (CurrentTenantId is null)
                    throw new ForbiddenException(CommonErrorKeys.TenantRequired);

                entityEntry.Entity.TenantId = CurrentTenantId.Value;
            }
            else if (entityEntry.State == EntityState.Modified || entityEntry.State == EntityState.Deleted)
            {
                var originalTenantId = entityEntry.Property<int>(nameof(ITenantEntity.TenantId)).OriginalValue;

                if (CurrentTenantId is null
                    || originalTenantId != CurrentTenantId.Value
                    || entityEntry.Entity.TenantId != CurrentTenantId.Value)
                    throw new ForbiddenException(CommonErrorKeys.TenantMismatch);
            }
        }
    }

    private static void KeepOriginalValue(PropertyEntry property)
    {
        property.CurrentValue = property.OriginalValue;
        property.IsModified = false;
    }

    #endregion
}
