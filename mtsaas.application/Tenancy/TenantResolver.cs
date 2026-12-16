using Infrastructure.Interfaces.Platform;
using Infrastructure.Tenancy;
using Microsoft.Extensions.Configuration;

namespace Services.Tenancy
{
    // {PlatformSubdomain}.{BaseDomain}  -> platform owner area
    // {subdomain}.{BaseDomain}          -> the tenant that owns this subdomain
    // anything else                     -> unknown host
    // Merchants and their staff sign in on the platform host too: their store comes from their account (UseUserTenantAsync).
    public class TenantResolver : ITenantResolver
    {
        private readonly ITenantRepository _tenantRepository;
        private readonly TenantContext _tenantContext;
        private readonly string _baseDomain;
        private readonly string _platformSubdomain;

        public TenantResolver(ITenantRepository tenantRepository, TenantContext tenantContext, IConfiguration configuration)
        {
            _tenantRepository = tenantRepository;
            _tenantContext = tenantContext;
            _baseDomain = (configuration["Tenancy:BaseDomain"] ?? string.Empty).Trim().ToLowerInvariant();
            _platformSubdomain = (configuration["Tenancy:PlatformSubdomain"] ?? "admin").Trim().ToLowerInvariant();
        }

        public async Task ResolveAsync(string host)
        {
            _tenantContext.SetUnknown();

            if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(_baseDomain))
                return;

            host = host.Trim().TrimEnd('.').ToLowerInvariant();

            var suffix = "." + _baseDomain;
            if (!host.EndsWith(suffix, StringComparison.Ordinal))
                return;

            var subdomain = host[..^suffix.Length];
            if (subdomain.Length == 0 || subdomain.Contains('.'))
                return;

            if (subdomain == _platformSubdomain)
            {
                _tenantContext.SetPlatform();
                return;
            }

            var tenant = await _tenantRepository.GetBySubdomainAsync(subdomain);
            if (tenant == null)
                return;

            _tenantContext.SetTenant(tenant.Id, tenant.Subdomain, tenant.BrandName, tenant.IsActive);
        }

        public async Task<bool> UseUserTenantAsync(int tenantId)
        {
            var tenant = await _tenantRepository.GetByIdAsync(tenantId);
            if (tenant == null)
                return false;

            _tenantContext.SetUserTenant(tenant.Id, tenant.Subdomain, tenant.BrandName, tenant.IsActive);
            return true;
        }
    }
}
