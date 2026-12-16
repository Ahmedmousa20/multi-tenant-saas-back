using Core.Tenancy;

namespace Infrastructure.Tenancy
{
    // Scoped. Filled once per request by the tenant resolver from the host. On the shared admin host
    // the tenant comes from the signed-in user instead (SetUserTenant), after authentication.
    public class TenantContext : ITenantContext
    {
        public HostType HostType { get; private set; } = HostType.Unknown;
        public int? TenantId { get; private set; }
        public string? Subdomain { get; private set; }
        public string? BrandName { get; private set; }
        public bool IsTenantActive { get; private set; }

        public void SetUnknown()
        {
            HostType = HostType.Unknown;
            TenantId = null;
            Subdomain = null;
            BrandName = null;
            IsTenantActive = false;
        }

        public void SetPlatform()
        {
            HostType = HostType.Platform;
            TenantId = null;
            Subdomain = null;
            BrandName = null;
            IsTenantActive = false;
        }

        // Admin host: the host stays the platform host, the data is the store of the signed-in user.
        public void SetUserTenant(int tenantId, string subdomain, string brandName, bool isActive)
        {
            HostType = HostType.Platform;
            TenantId = tenantId;
            Subdomain = subdomain;
            BrandName = brandName;
            IsTenantActive = isActive;
        }

        public void SetTenant(int tenantId, string subdomain, string brandName, bool isActive)
        {
            HostType = HostType.Tenant;
            TenantId = tenantId;
            Subdomain = subdomain;
            BrandName = brandName;
            IsTenantActive = isActive;
        }
    }
}
