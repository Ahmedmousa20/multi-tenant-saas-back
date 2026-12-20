using Core.Constants;
using Core.Models.Auth;
using Core.SharedModels.Response;
using Infrastructure.Configuration;
using Infrastructure.Persistence.Data;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Authorization;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Middlewares;
using Services.Certificates;
using Services.Error;
using Services.FileUpload;
using Services.Mapping;
using Services.Modules.Merchant.Notifications;
using Services.Seed;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using WebApi.Hubs;
using WebApi.Security;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers(options =>
{
    options.Filters.Add(new AuthorizeFilter());
    // Validation error keys use the same snake_case names as the JSON body
    options.ModelMetadataDetailsProviders.Add(new SystemTextJsonValidationMetadataProvider(JsonNamingPolicy.SnakeCaseLower));
})
    .AddJsonOptions(options =>
    {
        // Configure JSON serialization options to handle unmapped members Error in DTOs
        options.JsonSerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
        // JSON property names match the database column names (snake_case). Configured here once.
        options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower;
        options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.Never;
        options.JsonSerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles;
    })
    .ConfigureApiBehaviorOptions(options =>
    {
        // Disable the default model state validation response and use a ApiResponse object instead
        options.InvalidModelStateResponseFactory = context =>
        {
            var errorDetails = context.ModelState
                .Where(x => x.Value != null && x.Value.Errors.Count > 0)
                .ToDictionary(
                    kvp => kvp.Key,
                    kvp => kvp.Value!.Errors.Select(e => e.ErrorMessage).ToArray()
                );

            var response = ApiResponse<object>.Fail(ErrorMessages.ValidationFailed, ErrorMessages.GetDefaultMessage(ErrorMessages.ValidationFailed), errorDetails);

            return new BadRequestObjectResult(response);
        };
    });

// Same naming policy for the responses written outside MVC (middlewares, authentication events)
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower;
});

// The tenant is resolved from the request host. Behind a reverse proxy the original host arrives in X-Forwarded-Host.
// Only proxies on the same machine (or listed in "ReverseProxy") are trusted: see Security/ApiProtectionExtensions.cs.
// Protection against bots and abuse: rate limits (every API call, login, public orders), request size limits,
// CAPTCHA of the order form, security headers and the CSRF origin check.
builder.Services.AddApiProtection(builder.Configuration);

builder.Services.AddMemoryCache();

// Live notifications of the dashboard (SignalR hub at /api/hubs/notifications), with the same snake_case names as the REST API.
// The connections live in the memory of this server: with several API instances behind a load balancer,
// add a backplane (for example .AddStackExchangeRedis(...)) so every instance hears every order.
builder.Services.AddSignalR()
    .AddJsonProtocol(options => options.PayloadSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower);
builder.Services.AddSingleton<IOrderNotifier, SignalROrderNotifier>();
// Middleware to handle forbidden responses from unauthorized requests
builder.Services.AddSingleton<IAuthorizationMiddlewareResultHandler, CustomAuthorizationMiddlewareResultHandler>();

// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddTransient<GlobalExceptionHandlingMiddleware>();
builder.Services.AddTransient<TenantResolutionMiddleware>();
builder.Services.AddTransient<JwtCookieMiddleware>();
builder.Services.AddTransient<TenantAccessMiddleware>();

builder.Services.ImplementPersistence(builder.Configuration);

builder.Services.AddIdentityCore<ApplicationUser>(options =>
{
    options.Password.RequiredLength = 8;
    options.Password.RequireDigit = true;
    options.Password.RequireLowercase = false;
    options.Password.RequireUppercase = false;
    options.Password.RequireNonAlphanumeric = false;

    // 5 wrong passwords in a row lock the account for 15 minutes (checked in AuthService.LoginAsync)
    options.Lockout.AllowedForNewUsers = true;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
})
    .AddRoles<ApplicationRole>()
    .AddEntityFrameworkStores<ApplicationDBContext>();

builder.Services.Configure<JWT>(builder.Configuration.GetSection("JWT"));
builder.Services.AddSingleton(resolver =>
    resolver.GetRequiredService<IOptions<JWT>>().Value);

#region Asymmetric Authentication
var issuerSigningCertificate = new SigningIssuerCertificate(builder.Environment, builder.Configuration);
RsaSecurityKey issuerSigningKey = issuerSigningCertificate.GetIssuerSigningKey();
builder.Services.AddAuthentication(authOptions =>
{
    authOptions.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    authOptions.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
    .AddJwtBearer(options =>
    {
        options.RequireHttpsMetadata = false;
        options.SaveToken = false;
        // Claims keep the names they have inside the token: "uid", "roles", "tenant_id"
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidIssuer = builder.Configuration["JWT:Issuer"],
            ValidAudience = builder.Configuration["JWT:Audience"],
            IssuerSigningKey = issuerSigningKey,
            NameClaimType = "uid",
            RoleClaimType = "roles"
        };
        options.Events = new JwtBearerEvents
        {
            OnChallenge = context =>
            {
                context.HandleResponse();

                var response = ApiResponse<object>.Fail(ErrorMessages.Auth_AccessDenied, "Token is missing or invalid.");
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return context.Response.WriteAsJsonAsync(response);
            }
        };
    });
#endregion

// Auto Mapper Configurations
var mappingConfig = new MapperConfiguration(mc =>
{
    mc.AddProfile(new MappingProfile());
});
IMapper mapper = mappingConfig.CreateMapper();
builder.Services.AddSingleton(mapper);

var app = builder.Build();

// Creates or updates the database tables on startup (Database:MigrateOnStartup, on in production):
// a shared host such as MonsterASP has no way to run "dotnet ef database update" next to the site.
// Safe with one API instance; with several, run the migrations once from the deployment instead.
if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    using var migrationScope = app.Services.CreateScope();
    await migrationScope.ServiceProvider.GetRequiredService<ApplicationDBContext>().Database.MigrateAsync();
}

// Creates the platform owner account from configuration when none exists yet.
await app.SeedPlatformOwnerAsync();

// Configure the HTTP request pipeline.

app.UseForwardedHeaders();
app.UseApiProtection(app.Environment);

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(o =>
    {
        o.DocExpansion(Swashbuckle.AspNetCore.SwaggerUI.DocExpansion.None);
    });
}

app.UseDefaultFiles();
app.UseStaticFiles();

// Uploaded product images: /uploads/{tenant_id}/{file_name}
// With Storage:Provider = R2 the browser loads them from R2 (Storage:PublicBaseUrl) instead.
// Every image address then points to R2, so files uploaded before the move must be copied into the bucket (same {tenant_id}/{file_name} keys).
var uploadsRootPath = UploadPaths.GetRootPath(app.Configuration, app.Environment.ContentRootPath);
Directory.CreateDirectory(uploadsRootPath);
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(uploadsRootPath),
    RequestPath = UploadPaths.RequestPath
});

app.UseHttpsRedirection();
app.UseMiddleware<GlobalExceptionHandlingMiddleware>();
app.UseRouting();
app.UseMiddleware<TenantResolutionMiddleware>();
app.UseRateLimiter();
app.UseMiddleware<JwtCookieMiddleware>();
app.UseAuthentication();
app.UseMiddleware<TenantAccessMiddleware>();
app.UseAuthorization();
app.MapGet("/healthcheck", () => true);
app.MapControllers();
app.MapHub<NotificationsHub>(NotificationsHub.Path, options =>
{
    // An expired access token closes the connection: the browser reconnects and JwtCookieMiddleware renews the token
    options.CloseOnAuthenticationExpiration = true;
});

// The Angular build is served from wwwroot (same origin as the API). Every address that is not a file,
// an API call or the product page (/store/{store}/p/{id}, StorePagesController) opens index.html and Angular routes it.
app.MapFallback(async context =>
{
    var indexFile = app.Environment.WebRootFileProvider.GetFileInfo("index.html");

    if (context.Request.Path.StartsWithSegments("/api") || !indexFile.Exists)
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }

    context.Response.ContentType = "text/html; charset=utf-8";
    context.Response.Headers.CacheControl = "no-cache";
    await context.Response.SendFileAsync(indexFile);
});

app.Run();
