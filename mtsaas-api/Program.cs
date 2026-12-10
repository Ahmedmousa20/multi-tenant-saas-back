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
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Middlewares;
using Services.Certificates;
using Services.Error;
using Services.FileUpload;
using Services.Mapping;
using Services.Seed;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;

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
// Only proxies on the same machine are trusted by default.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
});

// Basic protection of the public "place order" end point: a limited number of orders
// per client address and store in a time window. The other end points are not limited.
var publicOrdersPermitLimit = builder.Configuration.GetValue<int?>("RateLimiting:PublicOrders:PermitLimit") ?? 10;
var publicOrdersWindowMinutes = builder.Configuration.GetValue<int?>("RateLimiting:PublicOrders:WindowMinutes") ?? 10;
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) =>
    {
        var response = ApiResponse<object>.Fail(ErrorMessages.TooManyRequests, ErrorMessages.GetDefaultMessage(ErrorMessages.TooManyRequests));
        await context.HttpContext.Response.WriteAsJsonAsync(response, cancellationToken);
    };
    options.AddPolicy(RateLimitPolicies.PublicOrders, httpContext =>
    {
        // Behind a reverse proxy the client address comes from X-Forwarded-For (UseForwardedHeaders below).
        var clientAddress = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var partitionKey = $"{httpContext.Request.Host.Host}|{clientAddress}";

        return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = publicOrdersPermitLimit,
            Window = TimeSpan.FromMinutes(publicOrdersWindowMinutes),
            QueueLimit = 0
        });
    });
});

builder.Services.AddMemoryCache();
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

// Creates the platform owner account from configuration when none exists yet.
await app.SeedPlatformOwnerAsync();

// Configure the HTTP request pipeline.

app.UseForwardedHeaders();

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

// The Angular build is served from wwwroot (same origin as the API). Every address that is not a file,
// an API call or the product page (/p/{id}, StorePagesController) opens index.html and Angular routes it.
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
