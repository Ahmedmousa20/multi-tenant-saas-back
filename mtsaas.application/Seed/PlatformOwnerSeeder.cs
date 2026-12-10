using Core.Constants;
using Core.Models.Auth;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Services.Seed
{
    // Creates the platform owner account on startup when no owner exists yet.
    // The credentials come from configuration (PlatformOwner:UserName / PlatformOwner:Password).
    public static class PlatformOwnerSeeder
    {
        public static async Task SeedPlatformOwnerAsync(this IHost app)
        {
            using var scope = app.Services.CreateScope();
            var provider = scope.ServiceProvider;

            var logger = provider.GetRequiredService<ILoggerFactory>().CreateLogger("PlatformOwnerSeeder");
            var configuration = provider.GetRequiredService<IConfiguration>();

            var userName = configuration["PlatformOwner:UserName"];
            var password = configuration["PlatformOwner:Password"];

            if (string.IsNullOrWhiteSpace(userName) || string.IsNullOrWhiteSpace(password))
            {
                logger.LogWarning("Platform owner was not seeded: PlatformOwner:UserName / PlatformOwner:Password are not configured.");
                return;
            }

            try
            {
                var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();

                var owners = await userManager.GetUsersInRoleAsync(RoleNames.PlatformOwner);
                if (owners.Count > 0)
                    return;

                var owner = new ApplicationUser
                {
                    UserName = userName,
                    RoleId = RoleIds.PlatformOwner,
                    TenantId = null,
                    IsActive = true
                };

                var result = await userManager.CreateAsync(owner, password);
                if (!result.Succeeded)
                {
                    logger.LogError("Platform owner was not seeded: {Errors}", string.Join("; ", result.Errors.Select(e => e.Description)));
                    return;
                }

                await userManager.AddToRoleAsync(owner, RoleNames.PlatformOwner);
                logger.LogInformation("Platform owner account '{UserName}' was created.", userName);
            }
            catch (Exception ex)
            {
                // Most likely the database is not created yet: apply the migrations, then start the API again.
                logger.LogWarning(ex, "Platform owner was not seeded. Make sure the migrations are applied.");
            }
        }
    }
}
