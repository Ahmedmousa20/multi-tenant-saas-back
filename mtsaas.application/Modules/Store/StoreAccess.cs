using Core.Exceptions;
using Core.Tenancy;
using Services.Error;

namespace Services.Modules.Store
{
    // The public storefront end points work only on the host of an active tenant.
    public static class StoreAccess
    {
        public static void EnsureOpen(ITenantContext tenantContext)
        {
            if (tenantContext.HostType != HostType.Tenant || tenantContext.TenantId == null)
                throw new NotFoundException(ErrorMessages.StoreNotFound);

            // Suspended subscription: nothing is shown and no order is accepted. The data is kept.
            if (!tenantContext.IsTenantActive)
                throw new ForbiddenException(ErrorMessages.StoreUnavailable);
        }
    }
}
