using Core.Constants;
using Core.Exceptions;
using Core.Tenancy;
using Services.Error;

namespace Middlewares
{
    // Runs after authentication, for protected endpoints only:
    // - a token is accepted only on the host it was issued for (owner on the platform host, merchant on the own subdomain)
    // - a merchant of a deactivated tenant is rejected with SUBSCRIPTION_SUSPENDED
    public class TenantAccessMiddleware : IMiddleware
    {
        private readonly ITenantContext _tenantContext;

        public TenantAccessMiddleware(ITenantContext tenantContext)
        {
            _tenantContext = tenantContext;
        }

        public async Task InvokeAsync(HttpContext context, RequestDelegate next)
        {
            var isAnonymousEndpoint = context.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() != null;

            if (!isAnonymousEndpoint && context.User.Identity?.IsAuthenticated == true)
            {
                var tokenTenantId = context.User.FindFirst("tenant_id")?.Value;

                var tokenMatchesHost = _tenantContext.HostType switch
                {
                    HostType.Platform => context.User.IsInRole(RoleNames.PlatformOwner) && string.IsNullOrEmpty(tokenTenantId),
                    HostType.Tenant => !string.IsNullOrEmpty(tokenTenantId) && tokenTenantId == _tenantContext.TenantId?.ToString(),
                    _ => false
                };

                if (!tokenMatchesHost)
                    throw new AuthenticationException(ErrorMessages.Auth_AccessDenied);

                if (_tenantContext.HostType == HostType.Tenant && !_tenantContext.IsTenantActive)
                    throw new ForbiddenException(ErrorMessages.SubscriptionSuspended);
            }

            await next(context);
        }
    }
}
