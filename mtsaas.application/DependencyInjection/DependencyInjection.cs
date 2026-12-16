using Core.Tenancy;
using Infrastructure.Interfaces;
using Infrastructure.Interfaces.Merchant;
using Infrastructure.Interfaces.Platform;
using Infrastructure.Persistence.Data;
using Infrastructure.Repository;
using Infrastructure.Repository.Merchant;
using Infrastructure.Repository.Platform;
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
        services.AddScoped<IStaffService, StaffService>();
        #endregion

        #region Store
        services.AddScoped<IStoreProductService, StoreProductService>();
        services.AddScoped<IStoreOrderService, StoreOrderService>();
        services.AddScoped<IStorePageService, StorePageService>();
        services.AddScoped<IStoreInfoService, StoreInfoService>();
        #endregion

        return services;
    }
}
