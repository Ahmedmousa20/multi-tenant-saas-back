using Core.Constants;
using Core.Exceptions;
using Core.Tenancy;
using Services.Error;
using Services.Tenancy;

namespace Middlewares
{
    // Runs after authentication, for protected endpoints only:
    // - every signed-in area lives on the platform (admin) host: the owner, and merchants with their staff.
    //   A store subdomain serves the public storefront only, so a token is never accepted there.
    // - the store of a merchant or staff member comes from the tenant_id of the token
    // - a user of a deactivated tenant is rejected with SUBSCRIPTION_SUSPENDED
    public class TenantAccessMiddleware : IMiddleware
    {
        private readonly ITenantContext _tenantContext;
        private readonly ITenantResolver _tenantResolver;

        public TenantAccessMiddleware(ITenantContext tenantContext, ITenantResolver tenantResolver)
        {
            _tenantContext = tenantContext;
            _tenantResolver = tenantResolver;
        }

        public async Task InvokeAsync(HttpContext context, RequestDelegate next)
        {
            var isAnonymousEndpoint = context.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() != null;

            if (!isAnonymousEndpoint && context.User.Identity?.IsAuthenticated == true)
            {
                var tokenTenantId = context.User.FindFirst("tenant_id")?.Value;

                if (_tenantContext.HostType != HostType.Platform)
                    throw new AuthenticationException(ErrorMessages.Auth_AccessDenied);

                if (string.IsNullOrEmpty(tokenTenantId))
                {
                    if (!context.User.IsInRole(RoleNames.PlatformOwner))
                        throw new AuthenticationException(ErrorMessages.Auth_AccessDenied);
                }
                else
                {
                    // A store account never acts as the platform owner
                    if (context.User.IsInRole(RoleNames.PlatformOwner)
                        || !int.TryParse(tokenTenantId, out var tenantId)
                        || !await _tenantResolver.UseUserTenantAsync(tenantId))
                        throw new AuthenticationException(ErrorMessages.Auth_AccessDenied);

                    if (!_tenantContext.IsTenantActive)
                        throw new ForbiddenException(ErrorMessages.SubscriptionSuspended);
                }
            }

            await next(context);
        }
    }
}
