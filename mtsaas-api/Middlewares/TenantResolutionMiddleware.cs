using Core.Exceptions;
using Core.Tenancy;
using Services.Error;
using Services.Tenancy;

namespace Middlewares
{
    // Resolves the tenant of the request from its host (subdomain) before anything else runs.
    public class TenantResolutionMiddleware : IMiddleware
    {
        private readonly ITenantResolver _tenantResolver;
        private readonly ITenantContext _tenantContext;

        public TenantResolutionMiddleware(ITenantResolver tenantResolver, ITenantContext tenantContext)
        {
            _tenantResolver = tenantResolver;
            _tenantContext = tenantContext;
        }

        public async Task InvokeAsync(HttpContext context, RequestDelegate next)
        {
            await _tenantResolver.ResolveAsync(context.Request.Host.Host);

            // The API only answers on the platform host or on the subdomain of an existing tenant.
            if (_tenantContext.HostType == HostType.Unknown && context.Request.Path.StartsWithSegments("/api"))
                throw new NotFoundException(ErrorMessages.StoreNotFound);

            await next(context);
        }
    }
}
