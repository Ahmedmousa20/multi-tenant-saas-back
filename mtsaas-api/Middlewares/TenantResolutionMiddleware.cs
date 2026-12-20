using Core.Exceptions;
using Core.Tenancy;
using Services.Error;
using Services.Tenancy;

namespace Middlewares
{
    // Resolves the tenant of the request before anything else runs (see TenantResolver).
    // The storefront names its store in the address, /store/{slug}/..., or for API calls in the "X-Store" header.
    public class TenantResolutionMiddleware : IMiddleware
    {
        public const string StoreHeader = "X-Store";
        public static readonly string StorePathPrefix = "/" + StoreAddress.PathPrefix;

        private readonly ITenantResolver _tenantResolver;
        private readonly ITenantContext _tenantContext;

        public TenantResolutionMiddleware(ITenantResolver tenantResolver, ITenantContext tenantContext)
        {
            _tenantResolver = tenantResolver;
            _tenantContext = tenantContext;
        }

        public async Task InvokeAsync(HttpContext context, RequestDelegate next)
        {
            await _tenantResolver.ResolveAsync(context.Request.Host.Host, GetStoreSlug(context.Request));

            // The API only answers on the platform host or for an existing store.
            if (_tenantContext.HostType == HostType.Unknown && context.Request.Path.StartsWithSegments("/api"))
                throw new NotFoundException(ErrorMessages.StoreNotFound);

            await next(context);
        }

        // /store/{slug}/... (pages such as the product page) or the X-Store header (API calls of the storefront)
        private static string? GetStoreSlug(HttpRequest request)
        {
            if (request.Path.StartsWithSegments(StorePathPrefix, out var rest) && rest.HasValue)
            {
                var slug = rest.Value!.TrimStart('/').Split('/', 2)[0];
                if (slug.Length > 0)
                    return slug;
            }

            var header = request.Headers[StoreHeader].ToString();
            return string.IsNullOrWhiteSpace(header) ? null : header;
        }
    }
}
