using Core.Constants;
using Core.Models.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configuration
{
    public class ApplicationRoleConfiguration : IEntityTypeConfiguration<ApplicationRole>
    {
        public void Configure(EntityTypeBuilder<ApplicationRole> builder)
        {
            #region ApplicationRoles Seeding
            // ConcurrencyStamp is fixed on purpose: a generated value would change on every migration.
            builder.HasData(
                new ApplicationRole
                {
                    Id = RoleIds.PlatformOwner,
                    Name = RoleNames.PlatformOwner,
                    NormalizedName = "PLATFORMOWNER",
                    ConcurrencyStamp = "7c1f0a52-91d3-4b6e-8f20-3a5d9e7b1c01"
                },
                new ApplicationRole
                {
                    Id = RoleIds.Merchant,
                    Name = RoleNames.Merchant,
                    NormalizedName = "MERCHANT",
                    ConcurrencyStamp = "e4a8b6d0-2f37-4c91-a5e8-6b0c4d2f8a02"
                },
                new ApplicationRole
                {
                    Id = RoleIds.MerchantStaff,
                    Name = RoleNames.MerchantStaff,
                    NormalizedName = "MERCHANTSTAFF",
                    ConcurrencyStamp = "b2d6f8a4-5c13-4e7a-9f0b-7c1e3a5d9b03"
                }
            );
            #endregion
        }
    }
}
