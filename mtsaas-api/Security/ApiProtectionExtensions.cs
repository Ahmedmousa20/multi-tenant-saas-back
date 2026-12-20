using Core.Constants;
using Core.SharedModels.Response;
using Core.Tenancy;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Services.Error;
using Services.Security;
using System.Net;
using System.Threading.RateLimiting;

namespace WebApi.Security
{
    // Protection of the API against bots and abuse. Every limit can be changed in appsettings.json
    // without a code change (sections "RateLimiting", "Limits", "Security", "Captcha", "ReverseProxy").
    public static class ApiProtectionExtensions
    {
        public static IServiceCollection AddApiProtection(this IServiceCollection services, IConfiguration configuration)
        {
            AddReverseProxySupport(services, configuration);
            AddRequestSizeLimits(services, configuration);
            AddRateLimits(services, configuration);

            // CAPTCHA of the public order form (Cloudflare Turnstile, off until the keys are set)
            services.AddHttpClient(TurnstileCaptchaVerifier.HttpClientName, client => client.Timeout = TimeSpan.FromSeconds(10));
            services.AddScoped<ICaptchaVerifier, TurnstileCaptchaVerifier>();

            services.AddTransient<SecurityHeadersMiddleware>();
            services.AddTransient<RequestOriginMiddleware>();

            return services;
        }

        // The address of the client is the key of every per-client limit.
        // Behind a reverse proxy (nginx, IIS ARR, Cloudflare...) the real address comes in X-Forwarded-For,
        // which is only believed when it comes from a proxy listed here. Default: proxies on the same machine.
        private static void AddReverseProxySupport(IServiceCollection services, IConfiguration configuration)
        {
            services.Configure<ForwardedHeadersOptions>(options =>
            {
                options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;

                foreach (var proxy in configuration.GetSection("ReverseProxy:KnownProxies").Get<string[]>() ?? Array.Empty<string>())
                {
                    if (IPAddress.TryParse(proxy, out var address))
                        options.KnownProxies.Add(address);
                }

                foreach (var network in configuration.GetSection("ReverseProxy:KnownNetworks").Get<string[]>() ?? Array.Empty<string>())
                {
                    if (System.Net.IPNetwork.TryParse(network, out var ipNetwork))
                        options.KnownIPNetworks.Add(ipNetwork);
                }
            });
        }

        // A small body for every request (JSON forms). The image upload gets its own, bigger limit
        // (see RequestOriginMiddleware.ApplyBodyLimit, which also applies both limits under IIS),
        // computed from "Uploads:MaxFileSizeMb" and "Uploads:MaxVideoSizeMb".
        private static void AddRequestSizeLimits(IServiceCollection services, IConfiguration configuration)
        {
            var maxBodyBytes = GetMaxBodyBytes(configuration);

            services.Configure<KestrelServerOptions>(options =>
            {
                options.Limits.MaxRequestBodySize = maxBodyBytes;
                options.Limits.MaxRequestHeadersTotalSize = 32 * 1024;
                options.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(30);
                options.AddServerHeader = false;
            });
        }

        public static long GetMaxBodyBytes(IConfiguration configuration)
            => (configuration.GetValue<int?>("Limits:MaxRequestBodyKb") ?? 512) * 1024L;

        public static long GetMaxUploadBodyBytes(IConfiguration configuration)
        {
            // The file (an image or a short video) is sent as base64 text in JSON: 4/3 of the file size, plus some room.
            var maxFileSizeMb = Math.Max(
                configuration.GetValue<int?>("Uploads:MaxFileSizeMb") ?? 10,
                configuration.GetValue<int?>("Uploads:MaxVideoSizeMb") ?? 20);
            return maxFileSizeMb * 1024L * 1024L * 4 / 3 + 64 * 1024;
        }

        private static void AddRateLimits(IServiceCollection services, IConfiguration configuration)
        {
            var global = ReadWindow(configuration, "Global", permitLimit: 300, windowMinutes: 1);
            var login = ReadWindow(configuration, "Login", permitLimit: 10, windowMinutes: 5);
            var publicOrders = ReadWindow(configuration, "PublicOrders", permitLimit: 10, windowMinutes: 10);

            services.AddRateLimiter(options =>
            {
                options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
                options.OnRejected = async (context, cancellationToken) =>
                {
                    if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                        context.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString();

                    var response = ApiResponse<object>.Fail(ErrorMessages.TooManyRequests, ErrorMessages.GetDefaultMessage(ErrorMessages.TooManyRequests));
                    await context.HttpContext.Response.WriteAsJsonAsync(response, cancellationToken);
                };

                // Every API call: a ceiling per client address, far above what a person clicks.
                options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
                {
                    if (!httpContext.Request.Path.StartsWithSegments("/api"))
                        return RateLimitPartition.GetNoLimiter("not-api");

                    return RateLimitPartition.GetFixedWindowLimiter("global|" + ClientAddress(httpContext), _ => global);
                });

                // Login (and change of password): slows down password guessing from one address.
                // The account itself is locked after 5 wrong passwords (Identity lockout, Program.cs).
                options.AddPolicy(RateLimitPolicies.Login, httpContext =>
                    RateLimitPartition.GetFixedWindowLimiter("login|" + ClientAddress(httpContext), _ => login));

                // The public "place order" end point: per client address and store.
                // All storefronts share one host (/store/{slug}), so the store is the resolved tenant, not the host.
                // Orders per phone number and duplicates are checked in StoreOrderService.
                options.AddPolicy(RateLimitPolicies.PublicOrders, httpContext =>
                    RateLimitPartition.GetFixedWindowLimiter(
                        $"orders|{httpContext.RequestServices.GetService<ITenantContext>()?.TenantId}|{ClientAddress(httpContext)}", _ => publicOrders));
            });
        }

        // Pipeline part, called from Program.cs right after UseForwardedHeaders.
        public static IApplicationBuilder UseApiProtection(this IApplicationBuilder app, IWebHostEnvironment environment)
        {
            if (!environment.IsDevelopment())
            {
                // Browsers remember to use HTTPS only (sent on HTTPS responses only)
                app.UseHsts();
            }

            app.UseMiddleware<SecurityHeadersMiddleware>();
            app.UseMiddleware<RequestOriginMiddleware>();
            return app;
        }

        private static string ClientAddress(HttpContext httpContext)
            => httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

        private static FixedWindowRateLimiterOptions ReadWindow(IConfiguration configuration, string name, int permitLimit, int windowMinutes)
        {
            return new FixedWindowRateLimiterOptions
            {
                PermitLimit = configuration.GetValue<int?>($"RateLimiting:{name}:PermitLimit") ?? permitLimit,
                Window = TimeSpan.FromMinutes(configuration.GetValue<int?>($"RateLimiting:{name}:WindowMinutes") ?? windowMinutes),
                QueueLimit = 0
            };
        }
    }
}
