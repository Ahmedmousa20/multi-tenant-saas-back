using Core.Tenancy;
using Infrastructure.Interfaces;
using Infrastructure.Interfaces.Merchant;
using Infrastructure.Interfaces.Platform;
using Infrastructure.Persistence.Data;
using Infrastructure.Repository;
using Infrastructure.Repository.Merchant;
using Infrastructure.Repository.Platform;
using Infrastructure.Storage;
using Core.Storage;
using Infrastructure.Tenancy;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Services.Authentication.Auth;
using Services.Certificates;
using Services.FileUpload;
using Services.Helper;
using Services.JwtSetting;
using Services.Modules.Merchant.Categories;
using Services.Modules.Merchant.ActivityLogs;
using Services.Modules.Merchant.Orders;
using Services.Modules.Merchant.Shipping;
using Services.Modules.Merchant.StoreSettings;
using Services.Modules.Merchant.Staff;
using Services.Modules.Merchant.Products;
using Services.Modules.Store.StoreOrders;
using Services.Modules.Store.StorePages;
using Services.Modules.Store.StoreProducts;
using Services.Modules.Platform.Tenants;
using Services.Modules.Store.StoreInfo;
using Services.Tenancy;

namespace Infrastructure.Configuration;

public static class DependencyInjection
{
    public static IServiceCollection ImplementPersistence(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        services.TryAddSingleton<IHttpContextAccessor, HttpContextAccessor>();
        services.AddHttpContextAccessor();

        #region Tenancy
        // One TenantContext per request: written by the resolver, read everywhere else through ITenantContext.
        services.AddScoped<TenantContext>();
        services.AddScoped<ITenantContext>(provider => provider.GetRequiredService<TenantContext>());
        services.AddScoped<ITenantResolver, TenantResolver>();
        #endregion

        #region Persistence
        // snake_case table and column names are configured here once for the whole model.
        services.AddDbContext<ApplicationDBContext>(option =>
            option
                .UseNpgsql(configuration.GetConnectionString("myConnection"))
                .UseSnakeCaseNamingConvention()
        );
        #endregion

        #region Repositories
        services.AddScoped(typeof(IGenericRepository<>), typeof(GenericRepository<>));
        services.AddScoped<ITenantRepository, TenantRepository>();
        services.AddScoped<ICategoryRepository, CategoryRepository>();
        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<IOrderRepository, OrderRepository>();
        #endregion

        #region Authentication
        services.AddSingleton<SigningAudienceCertificate>();
        services.AddScoped<ICreateToken, CreateToken>();
        services.AddScoped<IAuthService, AuthService>();
        #endregion

        #region Shared
        services.AddSingleton<IAppClock, AppClock>();
        AddFileStorage(services, configuration);
        services.AddScoped<IFileUploadService, FileUploadService>();
        #endregion

        #region Platform
        services.AddScoped<ITenantService, TenantService>();
        #endregion

        #region Merchant
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<IOrderService, OrderService>();
        services.AddScoped<IActivityLogService, ActivityLogService>();
        services.AddScoped<IShippingSettingsService, ShippingSettingsService>();
        services.AddScoped<IStoreSettingsService, StoreSettingsService>();
        services.AddScoped<IStaffService, StaffService>();
        // IOrderNotifier (live notifications of the dashboard) is registered by the API, which owns the SignalR hub
        #endregion

        #region Store
        services.AddScoped<IStoreProductService, StoreProductService>();
        services.AddScoped<IStoreOrderService, StoreOrderService>();
        services.AddScoped<IStorePageService, StorePageService>();
        services.AddScoped<IStoreInfoService, StoreInfoService>();
        #endregion

        return services;
    }

    // Storage:Provider = "R2" keeps uploads in Cloudflare R2, anything else in the local uploads folder.
    private static void AddFileStorage(IServiceCollection services, IConfiguration configuration)
    {
        var options = configuration.GetSection(StorageOptions.SectionName).Get<StorageOptions>() ?? new StorageOptions();

        if (options.UsesR2)
        {
            if (string.IsNullOrWhiteSpace(options.PublicBaseUrl))
                throw new InvalidOperationException("Storage:Provider is R2 but Storage:PublicBaseUrl is empty.");

            UploadPaths.ConfigurePublicBaseUrl(options.PublicBaseUrl);
            services.AddSingleton<IFileStorage>(_ => new R2FileStorage(options.R2));
        }
        else
        {
            UploadPaths.ConfigurePublicBaseUrl(null);
            services.AddSingleton<IFileStorage>(provider =>
            {
                var environment = provider.GetRequiredService<Microsoft.Extensions.Hosting.IHostEnvironment>();
                return new LocalFileStorage(UploadPaths.GetRootPath(configuration, environment.ContentRootPath));
            });
        }
    }
}
